using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Mastermind.App;
internal static class RichEditor
{
    public static void Edit(Window owner,WorkspaceViewModel vm,Card card)
    {
        var d=new EditorDialog(owner,"Edit text card",width:580);var title=d.TextField("Title",card.Title,required:true);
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
        if(!d.Ask())return;
        var range=new TextRange(text.Document.ContentStart,text.Document.ContentEnd);using var stream=new MemoryStream();range.Save(stream,DataFormats.Rtf);
        vm.Edit("Edit rich text",_=>{card.Title=title.Text.Trim();card.Body=range.Text.TrimEnd('\r','\n');card.RichText=Convert.ToBase64String(stream.ToArray());});
    }
}
