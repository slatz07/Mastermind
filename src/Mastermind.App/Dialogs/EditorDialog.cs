using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Mastermind.App;

internal sealed class EditorDialog:Window
{
    public StackPanel Fields{get;}=new();
    private readonly StackPanel buttons=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
    private readonly TextBlock error=new(){TextWrapping=TextWrapping.Wrap,Margin=new(0,6,0,2)};
    private readonly List<Func<string?>> validators=[];
    public EditorDialog(Window owner,string title,string? description=null,double width=430)
    {
        Style=(Style)FindResource(typeof(Window));
        Owner=owner;Title=title;Width=width;MaxHeight=Math.Max(480,SystemParameters.WorkArea.Height-70);MinWidth=330;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;SizeToContent=SizeToContent.Height;ShowInTaskbar=false;ResizeMode=ResizeMode.CanResizeWithGrip;
        var root=new DockPanel{Margin=new(22,18,22,17)};Content=root;
        var header=new StackPanel();header.Children.Add(new TextBlock{Text=title,FontSize=22,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        if(description!=null)header.Children.Add(new TextBlock{Text=description,Foreground=Theme.Get("Muted"),Margin=new(0,5,0,8),TextWrapping=TextWrapping.Wrap});
        DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var footer=new StackPanel();footer.Children.Add(error);footer.Children.Add(buttons);DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        root.Children.Add(new ScrollViewer{Content=Fields,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Max(300,SystemParameters.WorkArea.Height-240)});
        error.Foreground=Theme.Get("Accent");
    }
    public static TextBlock Caption(string name)=>new(){Text=name,FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=Theme.Get("Muted"),Margin=new(0,12,0,4),TextWrapping=TextWrapping.Wrap};
    public static TextBox Input(string value,bool multi=false)=>new(){Text=value,AcceptsReturn=multi,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,MinHeight=multi?72:31,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};
    public TextBox TextField(string label,string value="",bool multi=false,bool required=false)
    {
        Fields.Children.Add(Caption(label));var text=Input(value,multi);Fields.Children.Add(text);
        System.Windows.Automation.AutomationProperties.SetName(text,label);
        if(required)validators.Add(()=>string.IsNullOrWhiteSpace(text.Text)?label+" is required.":null);return text;
    }
    public TextBox NumberField(string label,double value,double min,double max)
    {
        var text=TextField(label,value.ToString(CultureInfo.InvariantCulture));validators.Add(()=>double.TryParse(text.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)&&v>=min&&v<=max?null:$"Enter {label.ToLowerInvariant()} between {min} and {max}.");return text;
    }
    public static double Number(TextBox box)=>double.Parse(box.Text,CultureInfo.InvariantCulture);
    public ColorField ColorPicker(string label,string initial,bool groupPalette=false)
    {
        Fields.Children.Add(Caption(label));var field=new ColorField(label,initial,groupPalette);Fields.Children.Add(field);
        Validate(()=>ValidColor(field.Hex)?null:"Enter a six-digit HEX color for "+label.ToLowerInvariant()+".");
        return field;
    }
    public TextBox OpacityField(double current)
    {
        var field=NumberField("Fill opacity",current,0,1);
        var presets=new WrapPanel{Margin=new(0,5,0,0)};Fields.Children.Add(presets);
        foreach(var (label,amount) in new[]{("Thin","0.2"),("Thick","0.5"),("Max","1.0")})
        {
            var button=new Button{Content=label+"  "+amount,Style=(Style)FindResource("Framed")};
            button.Click+=(_,_)=>field.Text=amount;presets.Children.Add(button);
        }
        return field;
    }
    public ComboBox Choice<T>(string label,IEnumerable<T> items,T selected)
    {
        Fields.Children.Add(Caption(label));var combo=new ComboBox{ItemsSource=items.ToArray(),MinHeight=30,SelectedItem=selected};Fields.Children.Add(combo);
        System.Windows.Automation.AutomationProperties.SetName(combo,label);return combo;
    }
    public CheckBox Check(string label,bool value){var c=new CheckBox{Content=label,IsChecked=value,Foreground=Theme.Get("Ink"),Margin=new(0,10,0,2)};Fields.Children.Add(c);return c;}
    public void Validate(Func<string?> check)=>validators.Add(check);
    public bool Ask(string confirm="Save")
    {
        var cancel=new Button{Content="Cancel",IsCancel=true,Margin=new(0,8,6,0)};buttons.Children.Add(cancel);
        var ok=new Button{Content=confirm,Style=(Style)FindResource("Primary"),IsDefault=true,Margin=new(0,8,0,0)};buttons.Children.Add(ok);
        ok.Click+=(_,_)=>{foreach(var f in validators)if(f() is string msg){error.Text=msg;return;}DialogResult=true;};
        Loaded+=(_,_)=>{if(Fields.Children.OfType<TextBox>().FirstOrDefault() is TextBox input){input.Focus();input.SelectAll();}};
        return ShowDialog()==true;
    }
    public static string? Prompt(Window owner,string title,string label,string value="")
    {var d=new EditorDialog(owner,title);var t=d.TextField(label,value,required:true);return d.Ask()?t.Text.Trim():null;}
    public static string[] Palette=>["#AD3C50","#CA7954","#DAAA45","#637D76","#516D93","#806381","#F3DE9D","#F1C9C7","#C8DCCA","#C9D9EB"];
    public static bool ValidColor(string value)=>value.Length==7&&value[0]=='#'&&value.Skip(1).All(Uri.IsHexDigit);
}
