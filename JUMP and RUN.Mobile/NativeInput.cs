using JUMP_and_RUN;
namespace JumpRun.Mobile;
internal static class NativeInput
{
    internal static GamePage Page;
    internal static object Surface;
#if DEBUG
    internal static string TestStorage;
    internal static bool PlaytestRequested;
#endif
    internal static bool Running=>Page?.Running==true;
    internal static bool Touch(long id,float x,float y,TouchPhase phase)
    {if(!Running)return false;Page.Contact(id,x,y,phase);return true;}
    internal static void Suspend()=>Page?.Suspend();
}
