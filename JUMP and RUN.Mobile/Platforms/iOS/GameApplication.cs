using Foundation;
using UIKit;
using GameController;
using JUMP_and_RUN;
namespace JumpRun.Mobile;
[Register("GameApplication")]
public sealed class GameApplication : UIApplication
{
    public override void SendEvent(UIEvent e)
    {
        if(NativeInput.Running && NativeInput.Surface is UIView view && e.AllTouches!=null)
        {
            foreach(UITouch touch in e.AllTouches)
            {
                var p=touch.LocationInView(view);
                var phase=touch.Phase==UITouchPhase.Began?TouchPhase.Down:touch.Phase==UITouchPhase.Ended?TouchPhase.Up:touch.Phase==UITouchPhase.Cancelled?TouchPhase.Cancel:TouchPhase.Move;
                if(touch.Phase!=UITouchPhase.Stationary)NativeInput.Touch(touch.Handle.ToInt64(),(float)p.X,(float)p.Y,phase);
            }
        }
        base.SendEvent(e);
    }
    internal static void ConnectControllers()
    {
        foreach(var controller in GCController.Controllers)
        {
            if(controller.ExtendedGamepad==null)continue;
            controller.ExtendedGamepad.ValueChangedHandler=(pad,element)=>MainThread.BeginInvokeOnMainThread(()=>
            {
                var page=NativeInput.Page;if(page==null)return;
                page.ControllerAxis(Math.Abs(pad.DPad.XAxis.Value)>.2f?pad.DPad.XAxis.Value:pad.LeftThumbstick.XAxis.Value);
                page.ControllerKey("Jump",pad.ButtonA.Pressed);page.ControllerKey("Dash",pad.ButtonX.Pressed||pad.RightShoulder.Pressed);
                page.ControllerKey("Back",pad.ButtonB.Pressed);
            });
        }
    }
}
