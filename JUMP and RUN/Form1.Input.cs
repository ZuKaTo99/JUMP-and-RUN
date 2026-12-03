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
        private readonly HashSet<Keys> _heldKeys = new HashSet<Keys>();

        private bool leftHeld => _heldKeys.Contains(Keys.A) || _heldKeys.Contains(Keys.Left);
        private bool rightHeld => _heldKeys.Contains(Keys.D) || _heldKeys.Contains(Keys.Right);
        private bool jumpHeld => _heldKeys.Contains(Keys.Space);
        private bool _dashHeld => _heldKeys.Contains(Keys.ShiftKey)
            || _heldKeys.Contains(Keys.LShiftKey) || _heldKeys.Contains(Keys.RShiftKey);

        private string TrimName(string s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Spieler";
            s = s.Trim();
            if (s.Length <= max) return s;
            return s.Substring(0, max - 1) + "…";
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            bool dashWasHeld = _dashHeld;
            if (!_heldKeys.Add(e.KeyCode)) return;

            if (e.KeyCode == Keys.Escape)
            {
                ShowPauseMenu();
                return;
            }

            if (e.KeyCode == Keys.F11)
            {
                ToggleFullscreen();
                return;
            }

            if (e.KeyCode == Keys.Space)
                jumpBufferTimer = JumpBufferTime;

            // Dash / Air-Dash (Shift)
            if (e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.LShiftKey || e.KeyCode == Keys.RShiftKey)
            {
                if (!dashWasHeld)
                    TryStartDash();
            }

            if (e.KeyCode == Keys.R)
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
