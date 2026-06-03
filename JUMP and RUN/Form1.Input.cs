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
        private string TrimName(string s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Spieler";
            s = s.Trim();
            if (s.Length <= max) return s;
            return s.Substring(0, max - 1) + "…";
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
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

            if (!AutoRunner)
            {
                if (e.KeyCode == Keys.D || e.KeyCode == Keys.Right) rightHeld = true;
                if (e.KeyCode == Keys.A || e.KeyCode == Keys.Left) leftHeld = true;
            }

            if (e.KeyCode == Keys.Space)
            {
                if (!jumpHeld)
                {
                    jumpBufferTimer = JumpBufferTime;
                    jumpHeld = true;
                }
            }


            // Dash / Air-Dash (Shift)
            if (e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.LShiftKey || e.KeyCode == Keys.RShiftKey)
            {
                if (!_dashHeld)
                {
                    _dashHeld = true;
                    TryStartDash();
                }
            }

            if (e.KeyCode == Keys.R)
            {
                // manueller Reset -> Run gilt als beendet
                CaptureRunSummary();
                RecordRunIfMeaningful();
                CreateLevel();
            }
        }

        private void Form1_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
                jumpHeld = false;

            if (e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.LShiftKey || e.KeyCode == Keys.RShiftKey)
                _dashHeld = false;

            if (!AutoRunner)
            {
                if (e.KeyCode == Keys.D || e.KeyCode == Keys.Right) rightHeld = false;
                if (e.KeyCode == Keys.A || e.KeyCode == Keys.Left) leftHeld = false;
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
        }
    }
}
