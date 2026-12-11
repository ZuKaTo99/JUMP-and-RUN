using Android.Media;
using JUMP_and_RUN;
namespace JumpRun.Mobile;
internal static class NativeAudio
{
    private static SoundPool pool;
    private static readonly Dictionary<GameSound,int> sounds=new();
    private static readonly long[] last=new long[8];
    internal static async Task Initialize()
    {
        var attributes=new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game).SetContentType(AudioContentType.Sonification).Build();
        pool=new SoundPool.Builder().SetMaxStreams(8).SetAudioAttributes(attributes).Build();
        foreach(GameSound sound in Enum.GetValues<GameSound>())
        {
            string path=Path.Combine(FileSystem.CacheDirectory,sound+".wav");
            await File.WriteAllBytesAsync(path,GameAudio.Wave(sound));sounds[sound]=pool.Load(path,1);
        }
        GameAudio.MobilePlayback=Play;
    }
    private static void Play(GameSound sound)
    {
        long now=Environment.TickCount64;if(now-last[(int)sound]<45)return;last[(int)sound]=now;
        if(pool!=null && sounds.TryGetValue(sound,out int id)){float volume=AppSettings.Volume/100f;pool.Play(id,volume,volume,1,0,1);}
    }
    internal static void Suspend()=>pool?.AutoPause();
    internal static void Dispose(){GameAudio.MobilePlayback=null;pool?.Release();pool?.Dispose();pool=null;sounds.Clear();}
}
