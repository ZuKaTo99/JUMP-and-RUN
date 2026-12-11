using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void ShopHandles(Control control)
    {
        var handle=control.Handle;
        foreach(Control child in control.Controls) ShopHandles(child);
        control.PerformLayout();
    }
    static void CaptureShop(ShopForm shop,string file)
    {
        ShopHandles(shop); shop.PerformLayout(); Call(shop,"LayoutListColumns");
        using(var bitmap=new Bitmap(shop.Width,shop.Height))
        {
            shop.DrawToBitmap(bitmap,new Rectangle(Point.Empty,shop.Size)); bitmap.Save(file);
        }
    }
    static void TestShop(string output)
    {
        Expect(AppSettings.UsePlayer("Shop-UI"),"Cannot initialize isolated shop profile");
        AppSettings.AddCoins(1000); SaveEventually();
        using(var shop=new ShopForm())
        {
            ShopHandles(shop);
            Expect((bool)Call(shop,"SelectItem","skin_neon_red"),"Shop cannot select a skin");
            Expect(AppSettings.EquippedSkinId=="skin_default","Preview equipped an unpurchased item");
            int before=AppSettings.TotalCoins;
            Call(shop,"DoAction");
            Expect(AppSettings.TotalCoins==before-120,"Shop purchase charged the wrong price");
            Expect(AppSettings.OwnsItem("skin_neon_red") && AppSettings.EquippedSkinId=="skin_neon_red","Purchase did not grant and equip selected item");
            Expect((string)Get(Get(shop,"_selected"),"Id")=="skin_neon_red","Purchase jumped back to the first item");
            Expect(!((Button)Get(shop,"_action")).Enabled,"Active item can still be purchased");
            Call(shop,"DoAction"); Expect(AppSettings.TotalCoins==before-120,"Repeated purchase charged coins twice");
            Call(shop,"SelectItem","skin_default"); Call(shop,"DoAction");
            Expect(AppSettings.EquippedSkinId=="skin_default" && AppSettings.TotalCoins==880,"Equipping owned skin costs coins");
            Action<int> filter=category=>Call(shop,"SetCategory",category); var list=(ListView)Get(shop,"_list");
            filter(2);
            Expect(list.Items.Count==9 && list.Items.Cast<ListViewItem>().All(row=>Get(row.Tag,"Type").ToString()=="Trail"),"Trail filter shows wrong items");
            Call(shop,"SelectItem","trail_rainbow");
            CaptureShop(shop,Path.Combine(output,"shop-rainbow.png"));
            ((CheckBox)Get(shop,"_ownedOnly")).Checked=true;
            Expect(list.Items.Count==1 && ((string)Get(Get(shop,"_selected"),"Id"))=="trail_none","Owned filter retains a locked selection");
            var search=(TextBox)Get(shop,"_search"); search.Text="no-match-987";
            Expect(list.Items.Count==0 && Get(shop,"_selected")==null && !((Button)Get(shop,"_action")).Enabled,"Empty search leaves a stale purchase active");
            CaptureShop(shop,Path.Combine(output,"shop-empty.png"));
            search.Text=""; ((CheckBox)Get(shop,"_ownedOnly")).Checked=false; filter(0);
            Call(shop,"SelectItem","aura_gold"); Call(shop,"DoAction");
            Expect(AppSettings.TotalCoins==530 && AppSettings.EquippedAuraId=="aura_gold","Aura purchase failed");
            Call(shop,"SelectItem","trail_rainbow");
            Expect(!((Button)Get(shop,"_action")).Enabled && ((Label)Get(shop,"_ownership")).Text.Contains("120"),"Missing coin amount is incorrect");
            Call(shop,"DoAction");
            Expect(AppSettings.TotalCoins==530 && !AppSettings.OwnsItem("trail_rainbow"),"Unaffordable purchase changed inventory");
            filter(1); search.Text="Violet Pulse";
            Expect(list.Items.Count==1 && ((string)Get(Get(shop,"_selected"),"Id"))=="skin_violet_pulse","Search does not filter names");
            Expect(!((Label)Get(shop,"_feedback")).Text.Contains("Rainbow"),"Feedback refers to a previous selection");
            search.Text="";
            foreach(Size size in new[]{new Size(1080,660),new Size(900,600),new Size(1280,760)})
            {
                shop.ClientSize=size; Call(shop,"SelectItem","skin_neon_red");
                CaptureShop(shop,Path.Combine(output,"shop-"+size.Width+".png"));
                int columnsWidth=list.Columns.Cast<ColumnHeader>().Sum(column=>column.Width);
                Expect(columnsWidth<=list.ClientSize.Width,"Shop columns require horizontal scrolling: "+columnsWidth+" > "+list.ClientSize.Width+" at "+size);
                foreach(string field in new[]{"_action","_close","_preview","_title","_desc","_ownership"})
                {
                    var control=(Control)Get(shop,field);
                    Expect(control.Width>20 && control.Height>10 && control.Right<=control.Parent.ClientSize.Width+1 && control.Bottom<=control.Parent.ClientSize.Height+1,"Shop control clipped: "+field+" "+size);
                }
            }
        }
        SaveEventually(); AppSettings.UsePlayer("Shop-Other"); AppSettings.UsePlayer("Shop-UI");
        Expect(AppSettings.TotalCoins==530 && AppSettings.OwnsItem("skin_neon_red") && AppSettings.OwnsItem("aura_gold"),"Shop inventory lost after profile reload");
        Console.WriteLine("PASS: shop preview, purchase/equip, no duplicate charges, selection retention, filters, search, missing coins, three sizes and profile reload");
    }
    static void TestEnvironmentArt(string output)
    {
        var source=(Bitmap)Get(GameType("GameArt"),"CityPanorama");
        Expect(source.Width>source.Height && source.GetPixel(0,0).A==0,"City panorama has no transparent sky");
        var factory=(Bitmap)Call(GameType("GameArt"),"EnvironmentPanorama",1);
        var ruins=(Bitmap)Call(GameType("GameArt"),"EnvironmentPanorama",2);
        Expect(!ReferenceEquals(source,factory) && !ReferenceEquals(source,ruins) && !ReferenceEquals(factory,ruins),"Environment slots reuse the same panorama");
        Expect(factory.GetPixel(0,0).A==0 && ruins.GetPixel(0,0).A==0,"New environments have opaque skies");
        Expect(ReferenceEquals(factory,Call(GameType("GameArt"),"EnvironmentPanorama",9)) && ReferenceEquals(ruins,Call(GameType("GameArt"),"EnvironmentPanorama",10)),"Environment cycle does not repeat after 2400m");
        var environments=Enumerable.Range(0,8).Select(i=>(Bitmap)Call(GameType("GameArt"),"EnvironmentPanorama",i)).ToArray();
        Expect(environments.Distinct().Count()==8,"Some environments still use recolored city images");
        foreach(var panorama in environments)Expect(panorama.Width>panorama.Height && panorama.GetPixel(0,0).A==0,"Environment has an opaque sky or invalid dimensions");
        using(var game=Seeded(309))
        {
            Call(game,"CreateLevel"); Call(game,"ApplyCosmeticsFromSettings");
            string before=Geometry(game);
            foreach(int theme in Enumerable.Range(0,8))
            {
                Set(game,"_bgTheme",theme); Set(game,"cameraX",theme*311f);
                Set(game,"farthestX",(float)Get(game,"runStartX")+(theme*300f+20f)*50f);
                Set(game,"_difficultyTier",theme);
                var support=MainRoute(game).FirstOrDefault(platform=>platform.Rect.Right>=theme*311f+300f) ?? MainRoute(game).Last();
                Set(game,"playerX",Math.Max(support.Rect.Left+10f,Math.Min(theme*311f+240f,support.Rect.Right-54f)));
                Set(game,"playerY",support.Rect.Top-44f); Set(game,"onGround",true); Set(game,"invulnTimer",0f);
                RenderPlaythrough(game,Path.Combine(output,"environment-"+theme+".png"));
                var layer=(Bitmap)Get(game,"_cityBackdrop");
                Expect(layer.Width>0 && layer.Height>0 && layer.GetPixel(0,0).A==255 && layer.GetPixel(layer.Width-1,0).A==255,"Parallax strip has transparent copy edges");
                using(var bitmap=new Bitmap(900,500))
                using(Graphics g=Graphics.FromImage(bitmap)) Call(game,"DrawBackground",g);
                Expect(ReferenceEquals(layer,Get(game,"_cityBackdrop")),"Background layer rebuilt every frame");
                Expect(Geometry(game)==before,"Background rendering changed level geometry");
            }
            game.ClientSize=new Size(1920,1080);
            RenderPlaythrough(game,Path.Combine(output,"environment-fullhd.png"));
            foreach(int theme in Enumerable.Range(1,7))
            {
                Set(game,"_bgTheme",theme); Set(game,"farthestX",(float)Get(game,"runStartX")+(theme*300f+20f)*50f);
                Set(game,"_difficultyTier",theme);
                RenderPlaythrough(game,Path.Combine(output,"environment-fullhd-"+theme+".png"));
            }
        }
        TestEnvironmentTransitions(output);
        Console.WriteLine("PASS: eight distinct embedded panoramas, transparent skies, opaque copy edges, cache reuse, unchanged geometry and full-HD renders");
    }

    static void TestEnvironmentTransitions(string output)
    {
        using(var game=Seeded(310))
        {
            FlatPacingScene(game); Call(game,"PauseGameLoop");
            float start=(float)Get(game,"runStartX");
            foreach(float meters in new[]{299.9f,300f,599.9f,600f,899.9f,900f,2399.9f,2400f,2699.9f,2700f})
            {
                Set(game,"playerX",start+meters*50f); Set(game,"farthestX",start+meters*50f); Set(game,"velX",0f);
                Call(game,"UpdateGame",1f/180f);
                Expect((int)Get(game,"_bgTheme")== (int)(meters/300f),"Background changed at the wrong distance: "+meters);
            }
            Call(game,"PrepareBackgroundForRun");
            var seam=(Bitmap)Get(game,"_environmentSeam");
            var seamPixels=(int[])Get(game,"_environmentSeamPixels");
            Expect(seam.Width<=144 && seamPixels.Length*sizeof(int)==seam.Width*seam.Height*4,"Transition buffer is not bounded to its narrow seam");
            var layers=(Array)Get(game,"_environmentLayers");
            var cached=layers.Cast<object>().ToArray();
            Expect(cached.Length==8 && cached.All(layer=>layer!=null),"Environment cache is not prepared before running");
            Expect(ReferenceEquals(cached[0],Call(game,"GetEnvironmentLayer",8)),"Theme cycle allocates another cache slot");
            string geometry=Geometry(game);
            foreach(int theme in Enumerable.Range(1,10))
            using(var previous=new Bitmap(900,500))
            using(var current=new Bitmap(900,500))
            using(var frame=new Bitmap(900,500))
            {
                Set(game,"_bgTheme",theme); Set(game,"cameraX",137f); Call(game,"ResetRenderInterpolation");
                using(var g=Graphics.FromImage(previous)) Call(game,"DrawEnvironmentRegion",g,cached[(theme+7)%8],theme-1,game.ClientRectangle);
                using(var g=Graphics.FromImage(current)) Call(game,"DrawEnvironmentRegion",g,cached[theme%8],theme,game.ClientRectangle);
                foreach(float fraction in new[]{0f,0.25f,0.5f,0.75f,1f})
                {
                    Set(game,"farthestX",start+(theme*300f+fraction*12f)*50f);
                    Near((float)Call(game,"EnvironmentTransitionProgress"),fraction,"Environment transition has wrong distance progress");
                    using(var g=Graphics.FromImage(frame))
                    {
                        g.Clear(Color.Magenta); var mode=g.CompositingMode;
                        Call(game,"DrawEnvironment",g);
                        Expect(g.CompositingMode==mode,"Environment transition leaks graphics state");
                    }
                    for(int y=0;y<460;y+=29)
                    for(int x=0;x<900;x+=43)
                    {
                        Color pixel=frame.GetPixel(x,y);
                        Expect(pixel.A==255 && pixel.ToArgb()!=Color.Magenta.ToArgb(),"Transition leaves an unpainted region");
                        if(fraction==0f || fraction==1f)
                            Expect(pixel.ToArgb()==(fraction==0f?previous:current).GetPixel(x,y).ToArgb(),"Transition endpoint differs from its environment");
                        else if(fraction==0.5f && (x<380 || x>520))
                            Expect(pixel.ToArgb()==(x<380?previous:current).GetPixel(x,y).ToArgb(),"Transition loses the old or new environment outside its seam");
                    }
                    if(theme<=2)
                    {
                        Set(game,"playerX",377f); Set(game,"playerY",game.ClientSize.Height-40f-75f-44f); Set(game,"onGround",true);
                        Set(game,"_difficultyTier",theme);
                        RenderPlaythrough(game,Path.Combine(output,"transition-"+theme+"-"+(int)(fraction*100)+".png"));
                    }
                    Expect(cached.Where((layer,index)=>!ReferenceEquals(layer,layers.GetValue(index))).Count()==0,"Transition rebuilt a prepared layer");
                    Expect(ReferenceEquals(seamPixels,Get(game,"_environmentSeamPixels")),"Transition allocates another pixel buffer per frame");
                }
            }
            Expect(Geometry(game)==geometry,"Environment transition changed level geometry");
            game.ClientSize=new Size(960,540); Call(game,"PrepareBackgroundForRun");
            var resized=((Array)Get(game,"_environmentLayers")).Cast<object>().ToArray();
            Expect(resized.All(layer=>layer!=null) && resized.Where((layer,index)=>ReferenceEquals(layer,cached[index])).Count()==0,"Viewport resize retained stale environment images");
        }
        Console.WriteLine("PASS: real 300/600/900/2400/2700m boundaries, prepared bounded cache, five transition phases, cycle reuse and viewport cache replacement");
    }
}
