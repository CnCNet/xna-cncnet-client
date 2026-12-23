using ClientGUI;
using DTAClient.Domain;
using ClientCore.Extensions;
using Microsoft.Xna.Framework;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Diagnostics;
#if WINFORMS
using System.Runtime.InteropServices;
#endif
using ClientUpdater;

namespace DTAClient.DXGUI.Generic
{
    /// <summary>
    /// The update window, displaying the update progress to the user.
    /// </summary>
    public class UpdateWindow : XNAWindow
    {
        public delegate void UpdateCancelEventHandler(object sender, EventArgs e);
        public event UpdateCancelEventHandler UpdateCancelled;

        public delegate void UpdateCompletedEventHandler(object sender, EventArgs e);
        public event UpdateCompletedEventHandler UpdateCompleted;

        public delegate void UpdateFailureEventHandler(object sender, UpdateFailureEventArgs e);
        public event UpdateFailureEventHandler UpdateFailed;

        delegate void UpdateProgressChangedDelegate(string fileName, int filePercentage, int totalPercentage);
        delegate void FileDownloadCompletedDelegate(string archiveName);

        private const double DOT_TIME = 0.66;
        private const int MAX_DOTS = 5;
        private const double SPEED_SAMPLE_TIME = 1.0;
        private const double SPEED_SMOOTHING = 0.5;

        /// <summary>
        /// Seconds of receiving data needed before its rate is used for the time left.
        /// </summary>
        private const double MIN_RECEIVING_TIME = 0.05;

        /// <summary>
        /// Estimates of 100 days or more are shown as unknown.
        /// </summary>
        private const double MAX_TIME_LEFT_SECONDS = 100 * 24 * 60 * 60;

        public UpdateWindow(WindowManager windowManager) : base(windowManager)
        {

        }

        private XNALabel lblDescription;
        private XNALabel lblCurrentFileProgressPercentageValue;
        private XNALabel lblTotalProgressPercentageValue;
        private XNALabel lblCurrentFile;
        private XNALabel lblUpdaterStatus;
        private XNALabel lblDownloadSpeed;

        private XNAProgressBar prgCurrentFile;
        private XNAProgressBar prgTotal;
#if WINFORMS
        private TaskbarProgress tbp;
#endif

        private bool isStartingForceUpdate;

        bool infoUpdated = false;

        string currFileName = string.Empty;
        int currFilePercentage = 0;
        int totalPercentage = 0;
        int dotCount = 0;
        double currentDotTime = 0.0;

        bool isDownloading = false;
        bool isUnpacking = false;
        double downloadedKb = 0.0;
        double transferredKb = 0.0;
        double lastSampledKb = 0.0;
        double speedKbPerSecond = 0.0;
        string timeLeftText = "--";
        readonly Stopwatch speedStopwatch = new Stopwatch();
        double downloadStartTransferredKb = 0.0;
        readonly Stopwatch downloadStopwatch = new Stopwatch();
        int downloadedFileCount = 0;
        int lastRequestNumber = -1;
        double requestStartKb = 0.0;
        double lastReceivedKb = 0.0;
        double lastReceivedSeconds = 0.0;
        double receivingKb = 0.0;
        double receivingSeconds = 0.0;

        private static readonly object locker = new object();

        public override void Initialize()
        {
            Name = "UpdateWindow";
            ClientRectangle = new Rectangle(0, 0, 446, 270);
            BackgroundTexture = AssetLoader.LoadTexture("updaterbg.png");

            lblDescription = new XNALabel(WindowManager);
            lblDescription.Text = string.Empty;
            lblDescription.ClientRectangle = new Rectangle(12, 9, 0, 0);
            lblDescription.Name = nameof(lblDescription);

            var lblCurrentFileProgressPercentage = new XNALabel(WindowManager);
            lblCurrentFileProgressPercentage.Text = "Progress percentage of current file:".L10N("Client:Main:CurrentFileProgressPercentage");
            lblCurrentFileProgressPercentage.ClientRectangle = new Rectangle(12, 90, 0, 0);
            lblCurrentFileProgressPercentage.Name = nameof(lblCurrentFileProgressPercentage);

            lblCurrentFileProgressPercentageValue = new XNALabel(WindowManager);
            lblCurrentFileProgressPercentageValue.Text = "0%";
            lblCurrentFileProgressPercentageValue.ClientRectangle = new Rectangle(409, lblCurrentFileProgressPercentage.Y, 0, 0);
            lblCurrentFileProgressPercentageValue.Name = nameof(lblCurrentFileProgressPercentageValue);

            prgCurrentFile = new XNAProgressBar(WindowManager);
            prgCurrentFile.Name = nameof(prgCurrentFile);
            prgCurrentFile.Maximum = 100;
            prgCurrentFile.ClientRectangle = new Rectangle(12, 110, 422, 30);
            //prgCurrentFile.BorderColor = UISettings.WindowBorderColor;
            prgCurrentFile.SmoothForwardTransition = true;
            prgCurrentFile.SmoothTransitionRate = 10;

            lblCurrentFile = new XNALabel(WindowManager);
            lblCurrentFile.Name = nameof(lblCurrentFile);
            lblCurrentFile.ClientRectangle = new Rectangle(12, 142, 0, 0);

            var lblTotalProgressPercentage = new XNALabel(WindowManager);
            lblTotalProgressPercentage.Text = "Total progress percentage:".L10N("Client:Main:TotalProgressPercentage");
            lblTotalProgressPercentage.ClientRectangle = new Rectangle(12, 170, 0, 0);
            lblTotalProgressPercentage.Name = nameof(lblTotalProgressPercentage);

            lblTotalProgressPercentageValue = new XNALabel(WindowManager);
            lblTotalProgressPercentageValue.Text = "0%";
            lblTotalProgressPercentageValue.ClientRectangle = new Rectangle(409, lblTotalProgressPercentage.Y, 0, 0);
            lblTotalProgressPercentageValue.Name = nameof(lblTotalProgressPercentageValue);

            prgTotal = new XNAProgressBar(WindowManager);
            prgTotal.Name = nameof(prgTotal);
            prgTotal.Maximum = 100;
            prgTotal.ClientRectangle = new Rectangle(12, 190, prgCurrentFile.Width, prgCurrentFile.Height);
            //prgTotal.BorderColor = UISettings.WindowBorderColor;

            lblUpdaterStatus = new XNALabel(WindowManager);
            lblUpdaterStatus.Name = nameof(lblUpdaterStatus);
            lblUpdaterStatus.Text = "Preparing".L10N("Client:Main:StatusPreparing");
            lblUpdaterStatus.ClientRectangle = new Rectangle(12, 240, 0, 0);

            lblDownloadSpeed = new XNALabel(WindowManager);
            lblDownloadSpeed.Name = nameof(lblDownloadSpeed);
            lblDownloadSpeed.Text = string.Empty;
            lblDownloadSpeed.ClientRectangle = new Rectangle(12, 222, 0, 0);

            var btnCancel = new XNAClientButton(WindowManager);
            btnCancel.Name = "btnCancelUpdate";
            btnCancel.ClientRectangle = new Rectangle(301, 240, UIDesignConstants.BUTTON_WIDTH_133, UIDesignConstants.BUTTON_HEIGHT);
            btnCancel.Text = "Cancel".L10N("Client:Main:ButtonCancel");
            btnCancel.LeftClick += BtnCancel_LeftClick;

            AddChild(lblDescription);
            AddChild(lblCurrentFileProgressPercentage);
            AddChild(lblCurrentFileProgressPercentageValue);
            AddChild(prgCurrentFile);
            AddChild(lblCurrentFile);
            AddChild(lblTotalProgressPercentage);
            AddChild(lblTotalProgressPercentageValue);
            AddChild(prgTotal);
            AddChild(lblUpdaterStatus);
            AddChild(lblDownloadSpeed);
            AddChild(btnCancel);

            base.Initialize(); // Read theme settings from INI

            CenterOnParent();

            Updater.FileIdentifiersUpdated += Updater_FileIdentifiersUpdated;
            Updater.OnUpdateCompleted += Updater_OnUpdateCompleted;
            Updater.OnUpdateFailed += Updater_OnUpdateFailed;
            Updater.UpdateProgressChanged += Updater_UpdateProgressChanged;
            Updater.LocalFileCheckProgressChanged += Updater_LocalFileCheckProgressChanged;
            Updater.OnFileDownloadCompleted += Updater_OnFileDownloadCompleted;
#if WINFORMS

            tbp = new TaskbarProgress();
#endif
        }

        private void Updater_FileIdentifiersUpdated()
        {
            if (!isStartingForceUpdate)
                return;

            if (Updater.VersionState == VersionState.UNKNOWN)
            {
                XNAMessageBox.Show(WindowManager, "Force Update Failure".L10N("Client:Main:ForceUpdateFailureTitle"), "Checking for updates failed.".L10N("Client:Main:ForceUpdateFailureText"));
                AddCallback(new Action(CloseWindow), null);
                return;
            }
            else if (Updater.VersionState == VersionState.OUTDATED && Updater.ManualUpdateRequired)
            {
                UpdateCancelled?.Invoke(this, EventArgs.Empty);
                AddCallback(new Action(CloseWindow), null);
                return;
            }

            SetData(Updater.ServerGameVersion);
            Updater.StartUpdate();
            isStartingForceUpdate = false;
        }

        private void Updater_LocalFileCheckProgressChanged(int checkedFileCount, int totalFileCount)
        {
            AddCallback(new Action<int>(UpdateFileProgress),
                (checkedFileCount * 100 / totalFileCount));
        }

        private void UpdateFileProgress(int value)
        {
            prgCurrentFile.Value = value;
            lblCurrentFileProgressPercentageValue.Text = value + "%";
        }

        private void Updater_UpdateProgressChanged(string currFileName, int currFilePercentage, int totalPercentage)
        {
            lock (locker)
            {
                infoUpdated = true;
                this.currFileName = currFileName;
                this.currFilePercentage = currFilePercentage;
                this.totalPercentage = totalPercentage;
                downloadedKb = Updater.DownloadedKb;
                transferredKb = Updater.TransferredKb;

                if (!isDownloading)
                {
                    downloadStartTransferredKb = transferredKb;
                    downloadStopwatch.Restart();
                }

                downloadedFileCount = Updater.DownloadedFileCount;
                MeasureReceivingTime(Updater.DownloadRequestNumber, downloadStopwatch.Elapsed.TotalSeconds);

                // Start measuring again when the download starts or resumes after unpacking an archive
                if (!isDownloading || isUnpacking)
                {
                    isDownloading = true;
                    isUnpacking = false;
                    lastSampledKb = transferredKb;
                    speedStopwatch.Restart();
                }
            }
        }

        /// <summary>
        /// Adds up the time spent receiving data, which is the time between two progress reports of the
        /// same request once data has started arriving. This leaves out the time spent waiting for the
        /// first data of each file and between requests, which is counted per file instead.
        /// </summary>
        private void MeasureReceivingTime(int requestNumber, double seconds)
        {
            if (requestNumber != lastRequestNumber)
            {
                lastRequestNumber = requestNumber;
                requestStartKb = transferredKb;
                lastReceivedKb = transferredKb;
                lastReceivedSeconds = seconds;

                return;
            }

            if (transferredKb <= lastReceivedKb)
                return;

            if (lastReceivedKb > requestStartKb)
            {
                receivingKb += transferredKb - lastReceivedKb;
                receivingSeconds += seconds - lastReceivedSeconds;
            }

            lastReceivedKb = transferredKb;
            lastReceivedSeconds = seconds;
        }

        private void ResetDownloadSpeed()
        {
            lock (locker)
            {
                isDownloading = false;
                isUnpacking = false;
                downloadedKb = 0.0;
                transferredKb = 0.0;
                lastSampledKb = 0.0;
                speedKbPerSecond = 0.0;
                timeLeftText = "--";
                speedStopwatch.Reset();
                downloadStartTransferredKb = 0.0;
                downloadStopwatch.Reset();
                downloadedFileCount = 0;
                lastRequestNumber = -1;
                requestStartKb = 0.0;
                lastReceivedKb = 0.0;
                lastReceivedSeconds = 0.0;
                receivingKb = 0.0;
                receivingSeconds = 0.0;
            }

            lblDownloadSpeed.Text = string.Empty;
        }

        private void UpdateDownloadSpeed()
        {
            if (!isDownloading)
                return;

            if (isUnpacking)
            {
                lblDownloadSpeed.Text = string.Format("Unpacking, time left: {0}".L10N("Client:Main:UpdateUnpackingTimeLeft"), timeLeftText);
                return;
            }

            double elapsedSeconds = speedStopwatch.Elapsed.TotalSeconds;
            if (elapsedSeconds < SPEED_SAMPLE_TIME)
                return;

            double sampleSpeed = (transferredKb - lastSampledKb) / elapsedSeconds;
            speedKbPerSecond = speedKbPerSecond * (1.0 - SPEED_SMOOTHING) + sampleSpeed * SPEED_SMOOTHING;
            lastSampledKb = transferredKb;
            speedStopwatch.Restart();

            string speedText = speedKbPerSecond >= 1024.0
                ? string.Format("{0:0.0} MB/s", speedKbPerSecond / 1024.0)
                : string.Format("{0:0} KB/s", speedKbPerSecond);

            // An update is downloaded file by file, and each file adds a request and a check on top of the
            // time its data takes to arrive. The time left is therefore the remaining data at the rate it
            // arrives, plus the files left times the time each file has taken on top of that. Small files
            // arrive almost at once, so until enough of the arrival rate has been measured, the data is
            // taken to arrive instantly and only the time per file counts.
            double downloadSeconds = downloadStopwatch.Elapsed.TotalSeconds;
            double receivedKb = transferredKb - downloadStartTransferredKb;
            bool arrivalRateMeasured = receivingSeconds >= MIN_RECEIVING_TIME && receivingKb > 0;
            int filesStarted = Math.Min(downloadedFileCount + 1, Updater.UpdateFileCount);
            int filesLeft = Updater.UpdateFileCount - filesStarted;

            timeLeftText = "--";

            if (speedKbPerSecond >= 0.1 && filesStarted > 0 && (arrivalRateMeasured || filesLeft > 0))
            {
                double remainingKb = Math.Max(0.0, Updater.UpdateSizeInKb - downloadedKb);
                double transferSeconds = 0.0;
                double perFileSeconds = downloadSeconds / filesStarted;

                if (arrivalRateMeasured)
                {
                    double transferKbPerSecond = receivingKb / receivingSeconds;
                    transferSeconds = remainingKb / transferKbPerSecond;
                    perFileSeconds = Math.Max(0.0, downloadSeconds - (receivedKb / transferKbPerSecond)) / filesStarted;
                }

                double timeLeftSeconds = transferSeconds + (filesLeft * perFileSeconds);

                // A rate that has slowed to a trickle can give an estimate beyond what TimeSpan holds
                if (timeLeftSeconds < MAX_TIME_LEFT_SECONDS)
                {
                    var timeLeft = TimeSpan.FromSeconds(timeLeftSeconds);
                    timeLeftText = timeLeft.TotalHours >= 1.0
                        ? string.Format(@"{0}:{1:mm\:ss}", (int)timeLeft.TotalHours, timeLeft)
                        : timeLeft.ToString(@"m\:ss");
                }
            }

            lblDownloadSpeed.Text = string.Format("Speed: {0}, time left: {1}".L10N("Client:Main:UpdateDownloadSpeed"), speedText, timeLeftText);
        }

        private void HandleUpdateProgressChange()
        {
            if (!infoUpdated)
                return;

            infoUpdated = false;

            if (currFilePercentage < 0 || currFilePercentage > prgCurrentFile.Maximum)
                prgCurrentFile.Value = 0;
            else
                prgCurrentFile.Value = currFilePercentage;

            if (totalPercentage < 0 || totalPercentage > prgTotal.Maximum)
                prgTotal.Value = 0;
            else
                prgTotal.Value = totalPercentage;

            lblCurrentFileProgressPercentageValue.Text = prgCurrentFile.Value.ToString() + "%";
            lblTotalProgressPercentageValue.Text = prgTotal.Value.ToString() + "%";
            lblCurrentFile.Text = "Current file:".L10N("Client:Main:CurrentFile") + " " + currFileName;
            lblUpdaterStatus.Text = "Downloading files".L10N("Client:Main:DownloadingFiles");
#if WINFORMS

            /*/ TODO Improve the updater
             * When the updater thread in DTAUpdater.dll has completed the update, it will
             * restart the client right away without giving the UI thread a chance to
             * finish its tasks and free resources in a proper way.
             * Because of that, this function is sometimes executed when
             * the game window has already been hidden / removed, and the code below
             * will then crash the client, causing the user to see a KABOOM message
             * along with the successful update, which is likely quite confusing for the user.
             * The try-catch is a dirty temporary workaround.
             * /*/
            try
            {
                tbp.SetState(WindowManager.GetWindowHandle(), TaskbarProgress.TaskbarStates.Normal);
                tbp.SetValue(WindowManager.GetWindowHandle(), prgTotal.Value, prgTotal.Maximum);
            }
            catch
            {
            }
#endif
        }

        private void Updater_OnFileDownloadCompleted(string archiveName)
        {
            if (archiveName != null)
            {
                lock (locker)
                    isUnpacking = true;
            }

            AddCallback(new FileDownloadCompletedDelegate(HandleFileDownloadCompleted), archiveName);
        }

        private void HandleFileDownloadCompleted(string archiveName)
        {
            lblUpdaterStatus.Text = "Unpacking archive".L10N("Client:Main:UnpackingArchive");
        }

        private void Updater_OnUpdateCompleted()
        {
            AddCallback(new Action(HandleUpdateCompleted), null);
        }

        private void HandleUpdateCompleted()
        {
#if WINFORMS
            tbp.SetState(WindowManager.GetWindowHandle(), TaskbarProgress.TaskbarStates.NoProgress);
#endif
            UpdateCompleted?.Invoke(this, EventArgs.Empty);
        }

        private void Updater_OnUpdateFailed(Exception ex)
        {
            AddCallback(new Action<string>(HandleUpdateFailed), ex.Message);
        }

        private void HandleUpdateFailed(string updateFailureErrorMessage)
        {
#if WINFORMS
            tbp.SetState(WindowManager.GetWindowHandle(), TaskbarProgress.TaskbarStates.NoProgress);
#endif
            UpdateFailed?.Invoke(this, new UpdateFailureEventArgs(updateFailureErrorMessage));
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e)
        {
            if (!isStartingForceUpdate)
                Updater.StopUpdate();

            CloseWindow();
        }

        private void CloseWindow()
        {
            isStartingForceUpdate = false;

#if WINFORMS
            tbp.SetState(WindowManager.GetWindowHandle(), TaskbarProgress.TaskbarStates.NoProgress);
#endif
            UpdateCancelled?.Invoke(this, EventArgs.Empty);
        }

        public void SetData(string newGameVersion)
        {
            lblDescription.Text = string.Format(("Please wait while {0} is updated to version {1}.\nThis window will automatically close once the update is complete.\n\nThe client may also restart after the update has been downloaded.").L10N("Client:Main:UpdateVersionPleaseWait"), MainClientConstants.GAME_NAME_SHORT, newGameVersion);
            lblUpdaterStatus.Text = "Preparing".L10N("Client:Main:StatusPreparing");
            ResetDownloadSpeed();
        }

        public void ForceUpdate()
        {
            isStartingForceUpdate = true;
            lblDescription.Text = string.Format("Force updating {0} to latest version...".L10N("Client:Main:ForceUpdateToLatest"), MainClientConstants.GAME_NAME_SHORT);
            lblUpdaterStatus.Text = "Connecting".L10N("Client:Main:UpdateStatusConnecting");
            ResetDownloadSpeed();
            Updater.CheckForUpdates();
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            lock (locker)
            {
                HandleUpdateProgressChange();
                UpdateDownloadSpeed();
            }

            currentDotTime += gameTime.ElapsedGameTime.TotalSeconds;
            if (currentDotTime > DOT_TIME)
            {
                currentDotTime = 0.0;
                dotCount++;
                if (dotCount > MAX_DOTS)
                    dotCount = 0;
            }
        }

        public override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);

            float xOffset = 3.0f;

            for (int i = 0; i < dotCount; i++)
            {
                var wrect = lblUpdaterStatus.RenderRectangle();
                Renderer.DrawStringWithShadow(".", lblUpdaterStatus.FontIndex,
                    new Vector2(wrect.Right + xOffset, wrect.Bottom - 15.0f), lblUpdaterStatus.TextColor);
                xOffset += 3.0f;
            }
        }
    }

    public class UpdateFailureEventArgs : EventArgs
    {
        public UpdateFailureEventArgs(string reason)
        {
            this.reason = reason;
        }

        string reason = String.Empty;

        /// <summary>
        /// The returned error message from the update failure.
        /// </summary>
        public string Reason
        {
            get { return reason; }
        }
    }
#if WINFORMS

    /// <summary>
    /// For utilizing the taskbar progress bar introduced in Windows 7:
    /// http://stackoverflow.com/questions/1295890/windows-7-progress-bar-in-taskbar-in-c
    /// </summary>
    public class TaskbarProgress
    {
        public enum TaskbarStates
        {
            NoProgress = 0,
            Indeterminate = 0x1,
            Normal = 0x2,
            Error = 0x4,
            Paused = 0x8
        }

        [ComImportAttribute()]
        [GuidAttribute("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf")]
        [InterfaceTypeAttribute(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ITaskbarList3
        {
            // ITaskbarList
            [PreserveSig]
            void HrInit();
            [PreserveSig]
            void AddTab(IntPtr hwnd);
            [PreserveSig]
            void DeleteTab(IntPtr hwnd);
            [PreserveSig]
            void ActivateTab(IntPtr hwnd);
            [PreserveSig]
            void SetActiveAlt(IntPtr hwnd);

            // ITaskbarList2
            [PreserveSig]
            void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fFullscreen);

            // ITaskbarList3
            [PreserveSig]
            void SetProgressValue(IntPtr hwnd, UInt64 ullCompleted, UInt64 ullTotal);
            [PreserveSig]
            void SetProgressState(IntPtr hwnd, TaskbarStates state);
        }

        [GuidAttribute("56FDF344-FD6D-11d0-958A-006097C9A090")]
        [ClassInterfaceAttribute(ClassInterfaceType.None)]
        [ComImportAttribute()]
        private class TaskbarInstance
        {
        }

        private ITaskbarList3 taskbarInstance = (ITaskbarList3)new TaskbarInstance();

        public void SetState(IntPtr windowHandle, TaskbarStates taskbarState)
        {
            taskbarInstance.SetProgressState(windowHandle, taskbarState);
        }

        public void SetValue(IntPtr windowHandle, double progressValue, double progressMax)
        {
            taskbarInstance.SetProgressValue(windowHandle, (ulong)progressValue, (ulong)progressMax);
        }
    }
#endif
}
