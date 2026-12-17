using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mastermind.App;

public partial class MainWindow
{
    internal static string StampLabel(StampShape shape)=>shape switch
    {
        StampShape.LightningBolt=>"Lightning bolt",
        StampShape.Exclamation=>"Exclamation point (!)",
        StampShape.DoubleExclamation=>"Double exclamation point (!!)",
        _=>shape.ToString()
    };

    private void StampMenu(ContextMenu menu)
    {
        var stamps=new MenuItem{Header="Stamp"};
        menu.Items.Add(stamps);
        var hollow=new MenuItem{Header="Hollow",IsCheckable=true,StaysOpenOnClick=true};
        var full=new MenuItem{Header="Full",IsCheckable=true,StaysOpenOnClick=true};
        foreach(var shape in Enum.GetValues<StampShape>())
        {
            var option=new MenuItem{Header=StampLabel(shape),Tag=shape};
            option.Click+=(_,_)=>{
                menu.IsOpen=false;
                Surface.StampShape=shape;Surface.StampFull=full.IsChecked;
                SetTool(BoardTool.Stamp);
                Notice("Click to place a stamp. Drag a corner to resize it.");
            };
            stamps.Items.Add(option);
        }
        stamps.Items.Add(new Separator());stamps.Items.Add(hollow);stamps.Items.Add(full);
        void Fill(bool filled)
        {
            hollow.IsChecked=!filled;full.IsChecked=filled;
            foreach(var item in stamps.Items.OfType<MenuItem>())
                if(item.Tag is StampShape shape)
                    item.Icon=new Image{Width=16,Height=16,
                        Source=new DrawingImage(BoardSurface.StampDrawing(shape,filled,SystemColors.MenuTextBrush))};
        }
        hollow.Click+=(_,_)=>Fill(false);
        full.Click+=(_,_)=>Fill(true);
        Fill(false);
    }

    internal void EditStamp(Card c)
    {
        var dialog=new EditorDialog(this,"Edit Stamp Properties");
        var row=new DockPanel{Margin=new(0,14,0,2)};
        var preview=new Image{Width=60,Height=60};
        row.Children.Add(new Border{Background=Theme.Get("CanvasPaper"),BorderBrush=Theme.Get("Line"),
            BorderThickness=new(1),CornerRadius=new(6),Padding=new(10),Margin=new(0,0,16,0),Child=preview});
        var options=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        options.Children.Add(new TextBlock{Text=StampLabel(c.StampShape),FontWeight=FontWeights.SemiBold});
        var modes=new WrapPanel{Margin=new(0,10,0,0)};
        RadioButton Mode(string label,bool active)
        {
            var button=new RadioButton{Content=label,Foreground=Theme.Get("EditableInk"),IsChecked=active,Margin=new(0,0,16,0)};
            modes.Children.Add(button);return button;
        }
        var hollow=Mode("Hollow",!c.StampFull);
        var full=Mode("Full",c.StampFull);
        options.Children.Add(modes);row.Children.Add(options);dialog.Fields.Children.Add(row);
        var color=dialog.ColorPicker("Stamp color",c.Color);
        void Refresh()
        {
            if(!EditorDialog.ValidColor(color.Hex))return;
            preview.Source=new DrawingImage(BoardSurface.StampDrawing(c.StampShape,full.IsChecked==true,
                Theme.Brush(color.Hex),new Rect(0,0,c.Width,c.Height)));
        }
        hollow.Checked+=(_,_)=>Refresh();full.Checked+=(_,_)=>Refresh();color.Changed+=_=>Refresh();
        Refresh();
        if(!dialog.Ask())return;
        vm.Edit("Edit stamp",_=>{c.StampFull=full.IsChecked==true;c.Color=color.Hex;});
    }
}
