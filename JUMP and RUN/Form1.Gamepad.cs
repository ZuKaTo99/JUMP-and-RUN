namespace JUMP_and_RUN
{
    public partial class Form1
    {
        private GamepadState previousGamepad;
        private bool padLeft,padRight,padJump,padDash,padUsed;
        private void SyncGamepad()
        {
            previousGamepad=GamepadDevice.Read();
            if(previousGamepad.Connected && previousGamepad.Buttons!=0)padUsed=true;
            padLeft=padRight=padDash=false;padJump=previousGamepad.Down(0x1000);
        }
        private bool PollGamepadInput()
        {
            var state=GamepadDevice.Read();
            bool disconnected=previousGamepad.Connected && !state.Connected;
            ushort pressed=(ushort)(state.Buttons & ~previousGamepad.Buttons);previousGamepad=state;
            padLeft=state.Left;padRight=state.Right;padJump=state.Down(0x1000);padDash=state.Down(0x4200);
            if(disconnected && padUsed && _gameStarted)
            {padUsed=false;ShowPauseMenu();return true;}
            if(!state.Connected)return false;
            if(padLeft || padRight || pressed!=0)padUsed=true;
            if((pressed & 0x0010)!=0){ShowPauseMenu();return true;}
            if((pressed & 0x1000)!=0)jumpBufferTimer=JumpBufferTime;
            if((pressed & 0x4200)!=0)TryStartDash();
            return false;
        }
    }
}
