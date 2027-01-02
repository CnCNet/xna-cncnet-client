using ClientCore;
using Microsoft.Xna.Framework.Input;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Collections.Generic;

namespace ClientGUI
{
    /// <summary>
    /// A text box that stores entered messages and allows viewing them
    /// with the arrow keys, and completes nicknames with Tab.
    /// </summary>
    public class XNAChatTextBox : XNASuggestionTextBox
    {
        public XNAChatTextBox(WindowManager windowManager) : base(windowManager)
        {
            EnterPressed += XNAChatTextBox_EnterPressed;
        }

        private LinkedList<string> enteredMessages = new LinkedList<string>();
        private LinkedListNode<string> currentNode;

        private readonly NicknameCompleter nicknameCompleter = new NicknameCompleter();

        /// <summary>
        /// Gets the nicknames that Tab completes. Null disables nickname completion.
        /// </summary>
        public Func<IEnumerable<string>> NicknameProvider { get; set; }

        private void XNAChatTextBox_EnterPressed(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(Text))
                enteredMessages.AddFirst(Text);
        }

        protected override bool HandleKeyPress(Keys key)
        {
            if (key == Keys.Tab && NicknameProvider != null && !Keyboard.IsShiftHeldDown())
            {
                CompleteNickname();
                return true;
            }

            if (key != Keys.Tab)
                nicknameCompleter.Reset();

            if (key == Keys.Up)
            {
                if (currentNode == null)
                {
                    if (enteredMessages.First != null)
                        currentNode = enteredMessages.First;
                }
                else
                {
                    if (currentNode.Next != null)
                        currentNode = currentNode.Next;
                }

                if (currentNode != null)
                    Text = currentNode.Value;

                return true;
            }

            if (key == Keys.Down)
            {
                if (currentNode != null && currentNode.Previous != null)
                {
                    currentNode = currentNode.Previous;
                    Text = currentNode.Value;
                }

                return true;
            }

            currentNode = null;
            return base.HandleKeyPress(key);
        }

        private void CompleteNickname()
        {
            if (!nicknameCompleter.TryComplete(Text, InputPosition, NicknameProvider(), out string newText, out int newCursor))
                return;

            Text = newText;

            // End also scrolls the text so that the cursor stays visible
            // ponytail: a completion in the middle of a line longer than the box can leave the cursor scrolled out of view
            if (newCursor >= Text.Length)
                base.HandleKeyPress(Keys.End);
            else
                InputPosition = newCursor;
        }
    }
}
