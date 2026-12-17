using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static async Task VerifyStamps(MainWindow win,WorkspaceViewModel vm,BoardSurface surface,string root,Func<Action,Action<Window>,Task> dialog)
    {
        vm.Replace(Workspace.Empty("Stamp checks"));
        var group=new Card{Kind=CardKind.Group,Width=640,Height=300,Title="Annotations"};
        vm.Edit("Create group",w=>w.Board.Cards.Add(group));
        MenuItem[] StampChoices()
        {
            Click(Children<Button>(win).First(b=>Equals(b.Tag,"connection")));
            var menu=PresentationSource.CurrentSources.OfType<PresentationSource>().Where(s=>s.RootVisual!=null)
                .SelectMany(s=>Children<ContextMenu>(s.RootVisual)).First(m=>m.IsOpen);
            var entries=menu.Items.OfType<MenuItem>().ToArray();menu.IsOpen=false;
            var index=Array.FindIndex(entries,m=>Equals(m.Header,"Stamp"));
            Test(index>=0 && Equals(entries[index+1].Header,"Pin"),"Stamp sits directly above Pin");
            return entries[index].Items.OfType<MenuItem>().ToArray();
        }
        static void Choose(MenuItem item)=>item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,item));
        var options=StampChoices();
        Test(options.Take(6).Select(i=>i.Header.ToString()).SequenceEqual(["Heart","Star","Lightning bolt","Diamond",
            "Exclamation point (!)","Double exclamation point (!!)"]) && options.Single(i=>Equals(i.Header,"Hollow")).IsChecked,
            "All six stamps are offered in order with Hollow active");
        foreach(var shape in Enum.GetValues<StampShape>())
        {
            var point=new Vec(80+92*(int)shape,90);
            Choose(options[(int)shape]);
            Test(surface.Tool==BoardTool.Stamp && surface.StampShape==shape,"Activate "+shape+" stamp");
            surface.PlaceStamp(point);
            var stamp=surface.Primary!;
            Test(stamp.Kind==CardKind.Stamp && stamp.StampShape==shape && !stamp.StampFull && stamp.GroupId==group.Id &&
                Math.Abs(stamp.Bounds.Center.X-point.X)<.01 && Math.Abs(stamp.Bounds.Center.Y-point.Y)<.01 &&
                surface.Tool==BoardTool.Hand,"Place hollow "+shape+" at the click inside its group");
        }
        int RedPixels()
        {
            var snapshot=surface.Snapshot();
            var pixels=new byte[snapshot.PixelWidth*snapshot.PixelHeight*4];
            snapshot.CopyPixels(pixels,snapshot.PixelWidth*4,0);
            int count=0;
            for(int i=0;i<pixels.Length;i+=4)
                if(pixels[i]==0x45 && pixels[i+1]==0x35 && pixels[i+2]==0xDC)count++;
            return count;
        }
        var outlines=RedPixels();
        vm.Edit("Fill stamps",w=>{foreach(var stamp in w.Board.Cards.Where(c=>c.Kind==CardKind.Stamp))stamp.StampFull=true;});
        Test(outlines>0 && RedPixels()>outlines,"Export renders the outlines and adds ink for full stamps");
        vm.History.Undo();
        Choose(options.Single(i=>Equals(i.Header,"Full")));Choose(options[1]);
        surface.PlaceStamp(new(140,210));
        var star=surface.Primary!;
        Test(star.StampFull && Codec.Clone(star).StampShape==StampShape.Star,"Full stamp choice applies on placement");
        surface.Fit();Capture(win,System.IO.Path.Combine(root,"stamps.png"));
        var box=star.Bounds;
        foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1})
        {
            var corner=new Vec(x<0?box.X:box.Right,y<0?box.Y:box.Bottom);
            var resized=Codec.Clone(star);
            BoardSurface.ResizeStamp(resized,box,corner,new(x*14,y*10));
            Test(surface.HitStampHandle(box,corner) && !surface.HitStampHandle(box,box.Center) &&
                resized.Bounds==new Box(box.X+(x<0?-14:0),box.Y+(y<0?-10:0),box.W+14,box.H+10),
                $"Resize from corner ({x}, {y}) keeps the opposite corner fixed");
        }
        await dialog(()=>win.EditStamp(star),d=>{
            Children<RadioButton>(d).Single(b=>Equals(b.Content,"Hollow")).IsChecked=true;
            Click(Children<Button>(d).Single(b=>Equals(b.ToolTip,"Blue")));
            var hex=Children<TextBox>(d).Single(t=>AutomationProperties.GetName(t)=="Stamp color HEX");
            Test(hex.Text=="#2563EB" && Children<Slider>(d).Any(s=>AutomationProperties.GetName(s)=="Stamp color brightness"),
                "Stamp color swatches and picker share a HEX field");
            hex.Text="#15703A";Click(Children<Button>(d).Single(b=>b.IsDefault));
        });
        Test(!star.StampFull && star.Color=="#15703A","Edit Stamp Properties saves hollow mode and custom color");
        vm.History.Undo();
        Test(vm.Board.Cards.Last() is {StampFull:true,Color:"#DC3545"},"Undo restores the fill and color together");
    }
}
