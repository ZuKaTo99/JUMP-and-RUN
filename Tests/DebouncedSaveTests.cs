using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void FireSaveTimer(Type store)
    {
        var timer=(System.Windows.Forms.Timer)Get(store,"_saveDebounce");
        var field=typeof(System.Windows.Forms.Timer).GetFields(Flags).First(f=>f.FieldType==typeof(EventHandler));
        ((EventHandler)field.GetValue(timer))(timer,EventArgs.Empty);
    }

    static void TestDebouncedSaves(string output)
    {
        Type writer=GameType("BackgroundFileWriter");Call(writer,"Flush");
        AppSettings.UsePlayer("Background-A");AppSettings.Save();PlayerStatsStore.Flush();
        int initial=AppSettings.TotalCoins,uiThread=Thread.CurrentThread.ManagedThreadId,workerThread=uiThread;
        string coalesced=Path.Combine(output,"latest-write.txt");
        using(var entered=new ManualResetEvent(false))
        using(var release=new ManualResetEvent(false))
        {
            SetStatic(writer,"WriteOverride",new Action<string,string[]>((path,lines)=>
            {
                workerThread=Thread.CurrentThread.ManagedThreadId;entered.Set();release.WaitOne();
                Call(GameType("PlayerProfiles"),"WriteAllLines",path,lines);
            }));
            try
            {
                AppSettings.AddCoins(3);FireSaveTimer(typeof(AppSettings));
                Expect(entered.WaitOne(2000),"Background profile writer did not start");
                Expect(workerThread!=uiThread,"Debounced file I/O still runs in the gameplay thread");
                AppSettings.AddCoins(4);
                PlayerStatsStore.AddCoins("Background-A",5);FireSaveTimer(typeof(PlayerStatsStore));
                PlayerStatsStore.AddCoins("Background-A",2);
                Expect(AppSettings.TotalCoins==initial+7,"Blocked write prevented coin collection");
                for(int i=1;i<=10;i++)Call(writer,"Enqueue",coalesced,new[]{i.ToString()});
            }
            finally {release.Set();Call(writer,"Flush");SetStatic(writer,"WriteOverride",null);}
        }
        Expect(File.ReadAllText(coalesced).Trim()=="10","Queued snapshots were not coalesced to the newest version");
        FireSaveTimer(typeof(AppSettings));FireSaveTimer(typeof(PlayerStatsStore));Call(writer,"Flush");
        FireSaveTimer(typeof(AppSettings));FireSaveTimer(typeof(PlayerStatsStore));
        Expect(!(bool)Get(typeof(AppSettings),"_dirty"),"New coin snapshot was not acknowledged after background save");
        Expect(!(bool)Get(typeof(PlayerStatsStore),"_dirty"),"New stats snapshot was not acknowledged after background save");
        string profile=(string)Call(typeof(AppSettings),"ProfilePath",Call(typeof(AppSettings),"ActivePlayerKey"));
        Expect(File.ReadAllText(profile).Contains("Coins="+(initial+7)),"An older background snapshot overwrote newer coins");
        Expect(PlayerStatsStore.Get("Background-A").CoinsLifetime==7,"Stats changed during background persistence");
        string statsFile=(string)Get(typeof(PlayerStatsStore),"FilePath");
        Expect(File.ReadAllText(statsFile).Contains("Background-A\t7\t"),"An older stats snapshot overwrote newer collected coins");
        AppSettings.UsePlayer("Background-B");AppSettings.AddCoins(2);FireSaveTimer(typeof(AppSettings));
        Expect(AppSettings.UsePlayer("Background-A") && AppSettings.TotalCoins==initial+7,"Switching profiles mixed pending coin snapshots");
        Expect(AppSettings.UsePlayer("Background-B") && AppSettings.TotalCoins==2,"Pending coins were lost at profile switch");
        AppSettings.UsePlayer("Background-A");
        SetStatic(writer,"WriteOverride",new Action<string,string[]>((_,__)=>{throw new IOException("Simulated background write failure");}));
        try
        {
            AppSettings.AddCoins(1);FireSaveTimer(typeof(AppSettings));Call(writer,"Flush");
            Expect((bool)Get(typeof(AppSettings),"_dirty"),"Failed asynchronous save was reported as persisted");
            PlayerStatsStore.AddCoins("Background-A",1);FireSaveTimer(typeof(PlayerStatsStore));Call(writer,"Flush");
            Expect((bool)Get(typeof(PlayerStatsStore),"_dirty"),"Failed asynchronous stats were reported as persisted");
        }
        finally {SetStatic(writer,"WriteOverride",null);}
        FireSaveTimer(typeof(AppSettings));Call(writer,"Flush");FireSaveTimer(typeof(AppSettings));
        Expect(!(bool)Get(typeof(AppSettings),"_dirty") && File.ReadAllText(profile).Contains("Coins="+(initial+8)),"Failed asynchronous save did not retry with the latest balance");
        FireSaveTimer(typeof(PlayerStatsStore));Call(writer,"Flush");FireSaveTimer(typeof(PlayerStatsStore));
        Expect(!(bool)Get(typeof(PlayerStatsStore),"_dirty") && File.ReadAllText(statsFile).Contains("Background-A\t8\t"),"Failed asynchronous stats did not retry with the latest counters");
        AppSettings.Save();PlayerStatsStore.Flush();AppSettings.UsePlayer("Regression");
        Console.WriteLine("PASS: blocked disk I/O stays off gameplay, immutable/coalesced snapshots, newer coins/stats, retries, explicit flush and profile isolation");
    }
}
