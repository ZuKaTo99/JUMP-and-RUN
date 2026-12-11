using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace JUMP_and_RUN
{
    public partial class Form1 : Form
    {
        protected override bool ProcessCmdKey(ref Message message,Keys keyData)
        {
            Keys key=keyData & Keys.KeyCode;
            if((KeyboardBindings.IsKey(InputAction.Pause,key) || KeyboardBindings.IsKey(InputAction.Fullscreen,key) || KeyboardBindings.IsKey(InputAction.Restart,key)) && GameWindowHooks.IsRepeatedKey(message))return true;
            return base.ProcessCmdKey(ref message,keyData);
        }
        private readonly HashSet<Keys> _heldKeys = new HashSet<Keys>();

        private bool leftHeld => padLeft || KeyboardBindings.IsHeld(InputAction.Left,_heldKeys);
        private bool rightHeld => padRight || KeyboardBindings.IsHeld(InputAction.Right,_heldKeys);
        private bool jumpHeld => padJump || KeyboardBindings.IsHeld(InputAction.Jump,_heldKeys);
        private bool _dashHeld => padDash || KeyboardBindings.IsHeld(InputAction.Dash,_heldKeys);

        private string TrimName(string s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Spieler";
            s = s.Trim();
            if (s.Length <= max) return s;
            return s.Substring(0, max - 1) + "…";
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if(_runResultPending || _runResultOpen)return;
            bool dashWasHeld = _dashHeld;
            if (!_heldKeys.Add(e.KeyCode)) return;
            padUsed=false;

            if (KeyboardBindings.IsKey(InputAction.Pause,e.KeyCode))
            {
                ShowPauseMenu();
                return;
            }

            if (KeyboardBindings.IsKey(InputAction.Fullscreen,e.KeyCode))
            {
                ToggleFullscreen();
                return;
            }

            if (KeyboardBindings.IsKey(InputAction.Jump,e.KeyCode))
                jumpBufferTimer = JumpBufferTime;

            // Dash / Air-Dash (Shift)
            if (KeyboardBindings.IsKey(InputAction.Dash,e.KeyCode))
            {
                if (!dashWasHeld)
                    TryStartDash();
            }

            if (KeyboardBindings.IsKey(InputAction.Restart,e.KeyCode))
                RestartRun();
        }

        private void Form1_KeyUp(object sender, KeyEventArgs e)
        {
            _heldKeys.Remove(e.KeyCode);
        }

        private void Form1_Load(object sender, EventArgs e)
        {
        }
    }
}
