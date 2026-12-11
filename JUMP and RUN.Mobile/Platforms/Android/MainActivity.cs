using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Hardware.Input;
using JUMP_and_RUN;
namespace JumpRun.Mobile;

[Activity(Theme="@style/Maui.SplashTheme",MainLauncher=true,Exported=true,LaunchMode=LaunchMode.SingleTop,ScreenOrientation=ScreenOrientation.SensorLandscape,
    ConfigurationChanges=ConfigChanges.ScreenSize|ConfigChanges.Orientation|ConfigChanges.UiMode|ConfigChanges.ScreenLayout|ConfigChanges.SmallestScreenSize|ConfigChanges.Density)]
public sealed class MainActivity : MauiAppCompatActivity,InputManager.IInputDeviceListener
{
    private readonly int[] location=new int[2];
    private int controller=-1;
    private InputManager input;
    protected override void OnCreate(Bundle state)
    {
#if DEBUG
        if(Intent?.GetBooleanExtra("jr.playtest",false)==true)
        {NativeInput.PlaytestRequested=true;NativeInput.TestStorage=Path.Combine(FilesDir.AbsolutePath,"device-tests","data",DateTime.UtcNow.ToString("yyyyMMddHHmmss"));}
#endif
        base.OnCreate(state);
        input=(InputManager)GetSystemService(InputService);input?.RegisterInputDeviceListener(this,new Handler(Looper.MainLooper));
        HideSystemBars();
    }
    private void HideSystemBars()
    {
        AndroidX.Core.View.WindowCompat.SetDecorFitsSystemWindows(Window,false);
        var controller=AndroidX.Core.View.WindowCompat.GetInsetsController(Window,Window.DecorView);
        controller.Hide(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars());
        controller.SystemBarsBehavior=AndroidX.Core.View.WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
    }
    public override void OnWindowFocusChanged(bool hasFocus){base.OnWindowFocusChanged(hasFocus);if(hasFocus)HideSystemBars();else NativeInput.Suspend();}
    public override bool DispatchTouchEvent(MotionEvent e)
    {
        if(e!=null && NativeInput.Running && NativeInput.Surface is Android.Views.View view)
        {
            view.GetLocationInWindow(location);float density=Resources.DisplayMetrics.Density;
            var action=e.ActionMasked;
            if(action==MotionEventActions.Cancel)NativeInput.Touch(0,0,0,TouchPhase.Cancel);
            else if(action==MotionEventActions.Move)
            {
                for(int i=0;i<e.PointerCount;i++)NativeInput.Touch(e.GetPointerId(i),(e.GetX(i)-location[0])/density,(e.GetY(i)-location[1])/density,TouchPhase.Move);
            }
            else if(action==MotionEventActions.Down || action==MotionEventActions.PointerDown || action==MotionEventActions.Up || action==MotionEventActions.PointerUp)
            {
                int i=e.ActionIndex;var phase=action==MotionEventActions.Down||action==MotionEventActions.PointerDown?TouchPhase.Down:TouchPhase.Up;
                NativeInput.Touch(e.GetPointerId(i),(e.GetX(i)-location[0])/density,(e.GetY(i)-location[1])/density,phase);
            }
            return true;
        }
        return base.DispatchTouchEvent(e);
    }
    public override bool OnGenericMotionEvent(MotionEvent e)
    {
        if(NativeInput.Running && e!=null && (e.Source & InputSourceType.Joystick)!=0)
        {controller=e.DeviceId;float axis=e.GetAxisValue(Axis.X);float hat=e.GetAxisValue(Axis.HatX);NativeInput.Page.ControllerAxis(Math.Abs(hat)>.2f?hat:axis);return true;}
        return base.OnGenericMotionEvent(e);
    }
    private bool Key(Keycode code,bool down,KeyEvent e)
    {
        string key=code==Keycode.ButtonA?"Jump":code==Keycode.ButtonX||code==Keycode.ButtonR1?"Dash":code==Keycode.ButtonStart?"Pause":code==Keycode.ButtonB?"Back":code==Keycode.DpadLeft?"Left":code==Keycode.DpadRight?"Right":"";
        if(key.Length==0)return false;
        if(e?.RepeatCount>0)return true;
        if(down && e!=null)controller=e.DeviceId;
        if(NativeInput.Running){NativeInput.Page.ControllerKey(key,down);return true;}
        NativeInput.Page?.TrackController(key,down);
        if(key=="Back" && down){NativeInput.Page?.Back();return true;}
        if(key=="Jump" && down && CurrentFocus!=null){CurrentFocus.PerformClick();return true;}
        return false;
    }
    public override bool OnKeyDown(Keycode code,KeyEvent e)=>Key(code,true,e)||base.OnKeyDown(code,e);
    public override bool OnKeyUp(Keycode code,KeyEvent e)=>Key(code,false,e)||base.OnKeyUp(code,e);
    protected override void OnPause(){NativeInput.Suspend();NativeAudio.Suspend();base.OnPause();}
    protected override void OnDestroy(){input?.UnregisterInputDeviceListener(this);if(IsFinishing)NativeAudio.Dispose();base.OnDestroy();}
    public void OnInputDeviceAdded(int id){ }
    public void OnInputDeviceChanged(int id){ }
    public void OnInputDeviceRemoved(int id){if(id==controller){controller=-1;NativeInput.Suspend();}}
}
