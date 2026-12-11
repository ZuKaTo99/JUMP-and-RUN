using AVFoundation;
using Foundation;
using JUMP_and_RUN;
namespace JumpRun.Mobile;
internal static class NativeAudio
{
    private static readonly Dictionary<GameSound,AVAudioPlayer> players=new();
    private static readonly long[] last=new long[8];
    private static NSObject connected,disconnected,interrupted;
    internal static async Task Initialize()
    {
        AVAudioSession.SharedInstance().SetCategory(AVAudioSessionCategory.Ambient,out _);
        foreach(GameSound sound in Enum.GetValues<GameSound>())
        {
            string path=Path.Combine(FileSystem.CacheDirectory,sound+".wav");await File.WriteAllBytesAsync(path,GameAudio.Wave(sound));
            var player=AVAudioPlayer.FromUrl(NSUrl.FromFilename(path));player?.PrepareToPlay();if(player!=null)players[sound]=player;
        }
        GameAudio.MobilePlayback=Play;
        connected=NSNotificationCenter.DefaultCenter.AddObserver(GameController.GCController.DidConnectNotification,_=>GameApplication.ConnectControllers());
        disconnected=NSNotificationCenter.DefaultCenter.AddObserver(GameController.GCController.DidDisconnectNotification,_=>MainThread.BeginInvokeOnMainThread(NativeInput.Suspend));
        interrupted=NSNotificationCenter.DefaultCenter.AddObserver(AVAudioSession.InterruptionNotification,_=>MainThread.BeginInvokeOnMainThread(NativeInput.Suspend));
        GameApplication.ConnectControllers();
    }
    private static void Play(GameSound sound)
    {
        long now=Environment.TickCount64;if(now-last[(int)sound]<45)return;last[(int)sound]=now;
        if(players.TryGetValue(sound,out var player)){player.Volume=AppSettings.Volume/100f;player.CurrentTime=0;player.Play();}
    }
    internal static void Suspend(){foreach(var player in players.Values)player.Stop();}
    internal static void Dispose(){foreach(var player in players.Values)player.Dispose();players.Clear();connected?.Dispose();disconnected?.Dispose();interrupted?.Dispose();GameAudio.MobilePlayback=null;}
}
