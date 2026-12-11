using JUMP_and_RUN;
namespace JumpRun.Mobile;
internal sealed partial class GamePage
{
    private void MainMenu()
    {
        world?.Dispose();world=null;screen=GameScreen.Main;returnScreen=GameScreen.Main;ResetInput();DeviceDisplay.KeepScreenOn=false;
        actions.Clear();commands.Clear();selection=0;panel.IsVisible=true;panel.BackgroundColor=Colors.Transparent;
        var stack=Stack();stack.WidthRequest=300;stack.HorizontalOptions=LayoutOptions.End;stack.VerticalOptions=LayoutOptions.Center;
        stack.Add(Text(AppSettings.PlayerName+"  ·  "+AppSettings.TotalCoins+" Münzen",15,Muted));
        stack.Add(ActionButton("Spielen",BeginRun,true));stack.Add(ActionButton("Offline-Shop",Shop));stack.Add(ActionButton("Profil & Einstellungen",()=>{returnScreen=GameScreen.Main;Settings();}));
        stack.Add(ActionButton("Bestenliste",Scores));stack.Add(ActionButton("Meilensteine",Milestones));stack.Add(Text(AppBuildInfo.DisplayVersion,11,Muted));
        panel.Content=new ScrollView {Content=stack};surface.Invalidate();
    }
    private void Settings()
    {
        screen=GameScreen.Settings;ResetActions();var content=Stack();
        var name=new Entry {Text=AppSettings.PlayerName,Placeholder="Spielername",TextColor=Colors.White,BackgroundColor=Card,IsEnabled=returnScreen!=GameScreen.Pause};
        content.Add(Text("Spielerprofil",15,Accent));content.Add(name);
        var profile=new Button {Text="Profil übernehmen",IsEnabled=name.IsEnabled,BackgroundColor=Card,TextColor=Colors.White};
        profile.Clicked+=(_,__)=>{if(AppSettings.UsePlayer(name.Text)){AppSettings.Save();name.Text=AppSettings.PlayerName;}};content.Add(profile);
        if(!name.IsEnabled)content.Add(Text("Profilwechsel im Hauptmenü",12,Muted));
        content.Add(Text("Lautstärke",15,Accent));var volume=new Slider {Minimum=0,Maximum=100,Value=AppSettings.Volume};
        volume.ValueChanged+=(_,e)=>AppSettings.Volume=(int)e.NewValue;volume.DragCompleted+=(_,__)=>AppSettings.Save();content.Add(volume);
        var hardcore=new Switch {IsToggled=AppSettings.AutoRun};hardcore.Toggled+=(_,e)=>{AppSettings.AutoRun=e.Value;AppSettings.Save();};
        content.Add(Text("Hardcore · gilt für den nächsten Run",15,Accent));content.Add(hardcore);
        SetPanel("EINSTELLUNGEN",new ScrollView {Content=content});((Grid)panel.Content).Add(ActionButton("Zurück",()=>{AppSettings.Save();Back();},true),1,0);
    }
    private void Shop()
    {
        screen=GameScreen.Shop;ResetActions();var root=new Grid {RowDefinitions=new RowDefinitionCollection {new RowDefinition(44),new RowDefinition(GridLength.Star)}};
        var category=new Picker {Title="Kategorie",TextColor=Colors.White,ItemsSource=new[]{"Skins","Schweife","Auren"},SelectedIndex=shopType};
        category.SelectedIndexChanged+=(_,__)=>{if(category.SelectedIndex>=0&&shopType!=category.SelectedIndex){shopType=category.SelectedIndex;Shop();}};
        root.Add(category,0,0);var rows=Stack();
        foreach(var item in ShopCatalog.Items.Where(item=>(int)item.Type==shopType))
        {
            bool owned=AppSettings.OwnsItem(item.Id);string equipped=item.Type==ShopItemType.Skin?AppSettings.EquippedSkinId:item.Type==ShopItemType.Trail?AppSettings.EquippedTrailId:AppSettings.EquippedAuraId;
            var row=new Grid {ColumnDefinitions=new ColumnDefinitionCollection {new ColumnDefinition(GridLength.Star),new ColumnDefinition(160)},ColumnSpacing=12,Padding=new Thickness(10),BackgroundColor=Card};
            var text=Stack();text.Add(Text(item.Name,16,Colors.White));text.Add(Text(item.Description,12,Muted));row.Add(text,0,0);
            var button=new Button {Text=item.Id==equipped?"Aktiv":owned?"Anlegen":item.Price+" Münzen",BackgroundColor=Color.FromArgb("#087D91"),TextColor=Colors.White,MinimumHeightRequest=46,IsEnabled=item.Id!=equipped&&(owned||AppSettings.TotalCoins>=item.Price)};
            button.Clicked+=(_,__)=>
            {
                if(!AppSettings.OwnsItem(item.Id))
                {if(!AppSettings.TrySpendCoins(item.Price))return;AppSettings.GrantItem(item.Id);}
                AppSettings.EquipItem(item.Id,item.Type);AppSettings.Save();Shop();
            };
            row.Add(button,1,0);rows.Add(row);
        }
        root.Add(new ScrollView {Content=rows},0,1);SetPanel("OFFLINE-SHOP",root,AppSettings.TotalCoins+" Münzen");((Grid)panel.Content).Add(ActionButton("Zurück",MainMenu,true),1,0);
    }
    private async void Scores()
    {
        screen=GameScreen.Scores;ResetActions();
        var grid=new Grid {RowDefinitions=new RowDefinitionCollection {new RowDefinition(44),new RowDefinition(GridLength.Star)}};
        var mode=new Picker {ItemsSource=new[]{"Alle Modi / Archiv","Normal","Hardcore","Archiv · Modus unbekannt"},SelectedIndex=0,TextColor=Colors.White};
        var list=new CollectionView {SelectionMode=SelectionMode.None,ItemTemplate=new DataTemplate(()=>
        {var label=new Label {FontSize=15,TextColor=Colors.White,Padding=new Thickness(8,10)};label.SetBinding(Label.TextProperty,".");return label;})};
        void Refresh()
        {
            var entries=HighscoreStore.LoadAll().AsEnumerable();
            if(mode.SelectedIndex>0){RunMode selected=mode.SelectedIndex==1?RunMode.Normal:mode.SelectedIndex==2?RunMode.Hardcore:RunMode.Unknown;entries=entries.Where(run=>run.Mode==selected);}
            list.ItemsSource=entries.OrderByDescending(run=>run.Score).Select((run,index)=>$"{index+1}.  {run.Name}   ·   {run.Score:N0} Punkte\n{run.Meters:N1} m   ·   {run.Coins} Münzen   ·   {run.Deaths} Tode   ·   {run.Mode}").ToArray();
        }
        mode.SelectedIndexChanged+=(_,__)=>Refresh();grid.Add(mode,0,0);grid.Add(list,0,1);SetPanel("BESTENLISTE",grid);((Grid)panel.Content).Add(ActionButton("Zurück",MainMenu,true),1,0);Refresh();
        await HighscoreStore.FlushPendingRunsAsync();if(screen==GameScreen.Scores)Refresh();
    }
    private void Milestones()
    {
        screen=GameScreen.Milestones;ResetActions();var done=AchievementStore.GetSnapshot();
        var list=new CollectionView {SelectionMode=SelectionMode.None,ItemsSource=AchievementStore.Catalog.Select(a=>(done.TryGetValue(a.Id,out bool unlocked)&&unlocked?"✓ ":"○ ")+a.Title+"\n"+a.Description).ToArray(),ItemTemplate=new DataTemplate(()=>
        {var label=new Label {TextColor=Colors.White,FontSize=15,Padding=new Thickness(8,10)};label.SetBinding(Label.TextProperty,".");return label;})};
        SetPanel("MEILENSTEINE",list);((Grid)panel.Content).Add(ActionButton("Zurück",MainMenu,true),1,0);
    }
}
