using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Mastermind.App;
internal static class RichEditor
{
    public static void Edit(Window owner,WorkspaceViewModel vm,Card card)
    {
        var sticky=card.Kind==CardKind.Sticky;
        var d=new EditorDialog(owner,sticky?"Edit sticky note":"Edit text card",width:540);var title=d.TextField("Title",card.Title,required:true);
        var text=new RichTextBox{Height=220,Padding=new(6),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Theme.Get("Panel"),Foreground=Theme.Get("Ink")};
        if(card.RichText!=null)
        {
            using var bytes=new MemoryStream(Convert.FromBase64String(card.RichText));new TextRange(text.Document.ContentStart,text.Document.ContentEnd).Load(bytes,DataFormats.Rtf);
        }
        else text.Document.Blocks.Add(new Paragraph(new Run(card.Body)));
        var tools=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var (name,command) in new[]{("Bold",EditingCommands.ToggleBold),("Italic",EditingCommands.ToggleItalic),("Underline",EditingCommands.ToggleUnderline),("Bullets",EditingCommands.ToggleBullets)})
            tools.Children.Add(new Button{Content=name,Command=command,CommandTarget=text});
        d.Fields.Children.Add(tools);d.Fields.Children.Add(text);
        var size=d.NumberField("Font size",card.TextSize,6,96);
        var ink=sticky?Theme.Contrast(card.Color):Theme.Get("Ink");
        var initial=card.FontColor??("#"+((SolidColorBrush)ink).Color.ToString()[3..]);
        var color=d.ColorPicker("Font color",initial);
        text.Background=sticky?Theme.Brush(card.Color):Theme.Get("Panel");
        text.Foreground=Theme.Brush(initial);text.FontSize=card.TextSize;
        bool changeSize=false,changeColor=false;
        void Format(DependencyProperty key,object value)=>new TextRange(text.Document.ContentStart,text.Document.ContentEnd).ApplyPropertyValue(key,value);
        size.TextChanged+=(_,_)=>{
            if(double.TryParse(size.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var v) && v is >=6 and <=96)
            {changeSize=true;text.FontSize=v;Format(TextElement.FontSizeProperty,v);}
        };
        color.Changed+=hex=>{changeColor=true;text.Foreground=Theme.Brush(hex);Format(TextElement.ForegroundProperty,text.Foreground);};
        if(!d.Ask())return;
        var range=new TextRange(text.Document.ContentStart,text.Document.ContentEnd);using var stream=new MemoryStream();range.Save(stream,DataFormats.Rtf);
        vm.Edit("Edit rich text",_=>{
            card.Title=title.Text.Trim();card.Body=range.Text.TrimEnd('\r','\n');card.RichText=Convert.ToBase64String(stream.ToArray());
            if(changeSize)card.FontSize=EditorDialog.Number(size);
            if(changeColor)card.FontColor=color.Hex;
        });
    }
}
