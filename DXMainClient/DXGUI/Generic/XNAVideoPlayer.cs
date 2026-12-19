#nullable enable
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using ClientCore.Launch;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using PlMpegNet;
using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using static PlMpegNet.PlMpeg;

namespace DTAClient.DXGUI.Generic
{
    /// <summary>
    /// Plays an MPEG-1 video with optional MP2 audio using PlMpegNet.
    /// The video is decoded on a background thread; the UI thread only uploads finished frames
    /// and submits audio. The panel's background texture is drawn until the first frame is ready
    /// and in place of the video if it can't be played.
    /// </summary>
    public class XNAVideoPlayer : XNAPanel
    {
        /// <summary>
        /// The longest stretch of time decoded in one step, in seconds, so a stall
        /// doesn't make the decoder chew through many frames at once.
        /// </summary>
        private const double MaxDecodeStep = 0.1;

        /// <summary>
        /// How much of the file is searched for the video and audio streams, in bytes.
        /// </summary>
        private const ulong ProbeSize = 5 * 1024 * 1024;

        /// <summary>
        /// The most audio buffers that may wait for playback. Audio that arrives
        /// while the queue is full is dropped instead of piling up in memory.
        /// </summary>
        private const int MaxQueuedAudioBuffers = 8;

        /// <summary>
        /// How long closing the player waits for the decode thread to stop.
        /// </summary>
        private static readonly TimeSpan DecodeThreadStopTimeout = TimeSpan.FromSeconds(2);

        /// <summary>
        /// How long after the last draw the video still counts as on screen, in seconds.
        /// With a fixed time step there can be several updates per draw.
        /// </summary>
        private const double DrawnRecentlySeconds = 0.25;

        public XNAVideoPlayer(WindowManager windowManager) : base(windowManager)
        {
            DrawBorders = false;

            // Purely visual; never take the cursor from controls drawn over the video.
            InputEnabled = false;

            // Kill() isn't called when the client exits, so stop decoding here too.
            windowManager.GameClosing += WindowManager_GameClosing;
        }

        /// <summary>
        /// The video file, looked up in the asset search paths
        /// (the theme folder, Resources, then the game folder).
        /// </summary>
        public string VideoFile { get; set; } = string.Empty;

        public bool Loop { get; set; } = true;

        /// <summary>
        /// The volume of the video's audio, multiplied by the client volume.
        /// Zero skips audio decoding.
        /// </summary>
        public float Volume { get; set; } = 1.0f;

        /// <summary>
        /// Whether playback is paused, for example while the video is covered by another window.
        /// Playback also pauses while the control isn't drawn, while the client window isn't focused
        /// and while a game is running.
        /// </summary>
        public bool Paused { get; set; }

        private Stream? stream;
        private Video? video;
        private Texture2D? texture;
        private DynamicSoundEffectInstance? sound;
        private Thread? decodeThread;

        private int frameWidth;
        private int frameHeight;

        // Triple-buffered frames: the decode thread writes into decodedFrame, swaps it with
        // pendingFrame, and the UI thread swaps pendingFrame with uploadFrame before uploading.
        private byte[] decodedFrame = Array.Empty<byte>();
        private byte[] pendingFrame = Array.Empty<byte>();
        private byte[] uploadFrame = Array.Empty<byte>();

        private readonly object syncRoot = new object();

        // Guarded by syncRoot.
        private double pendingSeconds;
        private bool isPendingFrameNew;
        private bool stopRequested;
        private bool decodeFailed;

        private readonly ConcurrentQueue<byte[]> audioQueue = new ConcurrentQueue<byte[]>();
        private volatile bool isAudioDisabled;

        private bool openAttempted;
        private bool hasFrame;
        private double secondsSinceDraw = double.MaxValue;

        protected override void ParseControlINIAttribute(IniFile iniFile, string key, string value)
        {
            switch (key)
            {
                case "VideoFile":
                    VideoFile = value;
                    return;
                case "Loop":
                    Loop = Conversions.BooleanFromString(value, true);
                    return;
                case "Volume":
                    Volume = Conversions.FloatFromString(value, 1.0f);
                    return;
            }

            base.ParseControlINIAttribute(iniFile, key, value);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            // INI attributes are applied after Initialize() for INI-defined extra controls,
            // so the video is opened on the first update instead.
            if (!openAttempted)
            {
                openAttempted = true;
                TryOpen();
            }

            if (video == null)
                return;

            bool failed;

            lock (syncRoot)
                failed = decodeFailed;

            if (failed)
            {
                // The background texture is drawn in place of the video from now on.
                Close();
                return;
            }

            // Only advance the video while someone can be watching it, so a covered video or a
            // client left open in the background doesn't keep a CPU core busy, least of all during a game.
            bool advance = secondsSinceDraw < DrawnRecentlySeconds && !Paused &&
                WindowManager.HasFocus && !GameSessionManager.IsGameRunning;

            secondsSinceDraw += gameTime.ElapsedGameTime.TotalSeconds;

            if (advance)
            {
                lock (syncRoot)
                {
                    pendingSeconds = Math.Min(pendingSeconds + gameTime.ElapsedGameTime.TotalSeconds, MaxDecodeStep);
                    Monitor.Pulse(syncRoot);
                }
            }

            UploadFrame();
            SubmitAudio();
        }

        public override void Draw(GameTime gameTime)
        {
            secondsSinceDraw = 0;

            base.Draw(gameTime);
        }

        protected override void DrawPanel()
        {
            if (hasFrame && texture != null)
                DrawTexture(texture, new Rectangle(0, 0, Width, Height), RemapColor);
            else
                base.DrawPanel();
        }

        public override void Kill()
        {
            WindowManager.GameClosing -= WindowManager_GameClosing;

            // Never open the video after this.
            openAttempted = true;
            Close();

            base.Kill();
        }

        private void WindowManager_GameClosing(object? sender, EventArgs e) => Close();

        private void TryOpen()
        {
            if (string.IsNullOrWhiteSpace(VideoFile))
            {
                Logger.Log("XNAVideoPlayer: " + Name + " has no VideoFile set.");
                return;
            }

            try
            {
                string? path = FindVideoFile(VideoFile);

                if (path == null)
                {
                    Logger.Log("XNAVideoPlayer: video file not found: " + VideoFile);
                    return;
                }

                Open(path);
            }
            catch (Exception ex)
            {
                Logger.Log("XNAVideoPlayer: failed to open " + VideoFile + ": " + ex);
                Close();
            }
        }

        private static string? FindVideoFile(string name)
        {
            foreach (string searchPath in AssetLoader.AssetSearchPaths)
            {
                FileInfo fileInfo = SafePath.GetFile(searchPath, name);

                if (fileInfo.Exists)
                    return fileInfo.FullName;
            }

            return null;
        }

        private void Open(string path)
        {
            stream = File.OpenRead(path);

            // The decoder scans the whole file for MPEG headers on this thread,
            // so turn away other formats before it starts.
            if (!StartsWithPackHeader(stream))
                throw new InvalidDataException("Not an MPEG-1 program stream (.mpg) file.");

            var openedVideo = Video.FromStream(stream);
            video = openedVideo;

            // Video's finalizer frees the decoder, which could happen under the decode thread
            // when the client exits. The decode thread disposes it instead.
            GC.SuppressFinalize(openedVideo);

            if (!openedVideo.Probe(ProbeSize))
                throw new InvalidDataException("No MPEG-1 video or audio stream found.");

            frameWidth = openedVideo.Width;
            frameHeight = openedVideo.Height;

            int maxTextureSize = GraphicsDevice.GraphicsProfile == GraphicsProfile.Reach ? 2048 : 4096;

            if (frameWidth <= 0 || frameHeight <= 0 || frameWidth > maxTextureSize || frameHeight > maxTextureSize)
                throw new InvalidDataException($"Unsupported video size {frameWidth}x{frameHeight} (at most {maxTextureSize}x{maxTextureSize}).");

            texture = new Texture2D(GraphicsDevice, frameWidth, frameHeight, false, SurfaceFormat.Color);

            decodedFrame = CreateFrameBuffer();
            pendingFrame = CreateFrameBuffer();
            uploadFrame = CreateFrameBuffer();

            openedVideo.Loop = Loop;
            openedVideo.VideoCallback = OnVideoFrame;
            openedVideo.AudioEnabled = TryCreateSound(openedVideo);

            Logger.Log($"XNAVideoPlayer: playing {path} ({frameWidth}x{frameHeight}, audio: {sound != null}).");

            Stream openedStream = stream;

            var thread = new Thread(() => DecodeLoop(openedVideo, openedStream))
            {
                IsBackground = true,
                Name = "XNAVideoPlayer",

                // The UI thread comes first if the decoder can't keep up.
                Priority = ThreadPriority.BelowNormal,
            };

            // Store the thread only once Start() has succeeded: Close() joins decodeThread,
            // and Join() throws on a thread that was never started.
            thread.Start();
            decodeThread = thread;
        }

        private static bool StartsWithPackHeader(Stream fileStream)
        {
            var header = new byte[4];
            int read = 0;

            while (read < header.Length)
            {
                int count = fileStream.Read(header, read, header.Length - read);

                if (count <= 0)
                    return false;

                read += count;
            }

            fileStream.Seek(0, SeekOrigin.Begin);

            return header[0] == 0x00 && header[1] == 0x00 && header[2] == 0x01 && header[3] == 0xBA;
        }

        private byte[] CreateFrameBuffer()
        {
            var buffer = new byte[frameWidth * frameHeight * 4];

            // plm_frame_to_rgba only writes the colour channels, so set alpha once up front.
            for (int i = 3; i < buffer.Length; i += 4)
                buffer[i] = 255;

            return buffer;
        }

        /// <summary>
        /// Sets up audio playback. Audio is optional, so a failure here only leaves the video silent.
        /// </summary>
        private bool TryCreateSound(Video openedVideo)
        {
            if (openedVideo.AudioStreamCount == 0 || Volume <= 0f)
                return false;

            try
            {
                openedVideo.AudioStreamNumber = 0;
                openedVideo.AudioCallback = OnAudioSamples;
                plm_set_audio_lead_time(openedVideo.Plm, 1152.0 / openedVideo.SampleRate);

                sound = new DynamicSoundEffectInstance(openedVideo.SampleRate, AudioChannels.Stereo);
                sound.Volume = GetSoundVolume();
                sound.Play();

                return true;
            }
            catch (Exception ex)
            {
                Logger.Log("XNAVideoPlayer: audio unavailable, playing without sound: " + ex.Message);

                DisposeSound();

                return false;
            }
        }

        private float GetSoundVolume() => MathHelper.Clamp(Volume * SoundPlayer.Volume, 0f, 1f);

        // Decode thread. Once started, it owns the decoder and the file and disposes them,
        // so the decoder is never freed while it's decoding.
        private void DecodeLoop(Video decodingVideo, Stream decodingStream)
        {
            try
            {
                while (true)
                {
                    double step;

                    lock (syncRoot)
                    {
                        while (!stopRequested && pendingSeconds <= 0)
                            Monitor.Wait(syncRoot);

                        if (stopRequested)
                            return;

                        step = pendingSeconds;
                        pendingSeconds = 0;
                    }

                    decodingVideo.Decode((float)step);

                    // Without looping, the last frame stays on screen.
                    if (plm_has_ended(decodingVideo.Plm) != 0)
                        return;
                }
            }
            catch (Exception ex)
            {
                Logger.Log("XNAVideoPlayer: decoding failed: " + ex);

                lock (syncRoot)
                    decodeFailed = true;
            }
            finally
            {
                // An exception escaping a background thread would end the client.
                try
                {
                    decodingVideo.Dispose();
                    decodingStream.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.Log("XNAVideoPlayer: freeing the decoder failed: " + ex.Message);
                }
            }
        }

        // Decode thread
        private void OnVideoFrame(plm_frame_t frame)
        {
            // The conversion writes through a pointer without bounds checks,
            // so never let a frame of another size near the buffer.
            if (frame.width != frameWidth || frame.height != frameHeight)
                return;

            plm_frame_to_rgba(frame, decodedFrame, frameWidth * 4);

            lock (syncRoot)
            {
                (decodedFrame, pendingFrame) = (pendingFrame, decodedFrame);
                isPendingFrameNew = true;
            }
        }

        // Decode thread
        private void OnAudioSamples(plm_samples_t samples)
        {
            if (isAudioDisabled || audioQueue.Count >= MaxQueuedAudioBuffers)
                return;

            int sampleCount = Math.Min((int)samples.count * 2, samples.interleaved.Length);

            if (sampleCount <= 0)
                return;

            // A fresh buffer each time: the sound instance may still be reading earlier ones.
            var buffer = new byte[sampleCount * 2];

            for (int i = 0; i < sampleCount; i++)
            {
                int value = (int)(samples.interleaved[i] * 32767f);
                short sample = (short)MathHelper.Clamp(value, short.MinValue, short.MaxValue);
                buffer[i * 2] = (byte)sample;
                buffer[i * 2 + 1] = (byte)(sample >> 8);
            }

            audioQueue.Enqueue(buffer);
        }

        private void UploadFrame()
        {
            if (texture == null)
                return;

            // Keep the frame for later while the device is lost or resetting.
            if (GraphicsDevice.GraphicsDeviceStatus != GraphicsDeviceStatus.Normal)
                return;

            lock (syncRoot)
            {
                if (!isPendingFrameNew)
                    return;

                (uploadFrame, pendingFrame) = (pendingFrame, uploadFrame);
                isPendingFrameNew = false;
            }

            try
            {
                // XNA refuses SetData on a texture that is still set on the device from the last draw.
                GraphicsDevice.Textures[0] = null;
                texture.SetData(uploadFrame);
                hasFrame = true;
            }
            catch (Exception ex)
            {
                Logger.Log("XNAVideoPlayer: uploading a frame failed: " + ex);
                Close();
            }
        }

        private void SubmitAudio()
        {
            if (sound == null)
                return;

            try
            {
                sound.Volume = GetSoundVolume();

                while (sound.PendingBufferCount < MaxQueuedAudioBuffers && audioQueue.TryDequeue(out byte[]? buffer))
                    sound.SubmitBuffer(buffer);
            }
            catch (Exception ex)
            {
                Logger.Log("XNAVideoPlayer: audio playback failed, continuing without sound: " + ex.Message);

                isAudioDisabled = true;
                DisposeSound();
            }
        }

        private void DisposeSound()
        {
            try
            {
                sound?.Stop();
                sound?.Dispose();
            }
            catch (Exception ex)
            {
                Logger.Log("XNAVideoPlayer: stopping audio failed: " + ex.Message);
            }

            sound = null;
        }

        private void Close()
        {
            Thread? thread = decodeThread;
            decodeThread = null;

            if (thread != null)
            {
                lock (syncRoot)
                {
                    stopRequested = true;
                    Monitor.Pulse(syncRoot);
                }

                // The thread frees the decoder itself once it stops, however long that takes.
                if (!thread.Join(DecodeThreadStopTimeout))
                    Logger.Log("XNAVideoPlayer: the decode thread did not stop in time.");
            }
            else
            {
                // Opening failed before the decode thread took the decoder over.
                video?.Dispose();
                stream?.Dispose();
            }

            video = null;
            stream = null;

            DisposeSound();
            isAudioDisabled = true;

            texture?.Dispose();
            texture = null;
            hasFrame = false;
        }
    }
}
