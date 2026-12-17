using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static void VerifyThemeMigration()
    {
        Test(Codec.Read<Preferences>("""{"Theme":"Midnight"}""").Theme==Appearance.CherryChocolate &&
             Codec.Read<Preferences>("""{"Theme":"Blackboard"}""").Theme==Appearance.Emerald &&
             Codec.Read<Preferences>("""{"Theme":1}""").Theme==Appearance.CherryChocolate &&
             Codec.Read<Preferences>("""{"Theme":3}""").Theme==Appearance.Emerald,
             "Legacy dark themes keep their palettes on upgrade");
        Test(Enum.GetValues<Appearance>().All(a=>Codec.Clone(new Preferences{Theme=a}).Theme==a),
             "Every theme survives saving and reopening, including the new Midnight and Blackboard");
    }

    private static void VerifyAppearancePicker(Window settings)
    {
        var picker=Children<ComboBox>(settings).Single();
        string[] names=["Paper","Corporate","Cherry Chocolate","Midnight","Galaxy","Cork","Blackboard","Glass",
            "Ruby","Sapphire","Emerald","Bubblegum","Mint Chocolate","Lavender"];
        Test(picker.Items.Cast<object>().Select(p=>p.ToString()).SequenceEqual(names) && picker.SelectedIndex==3,
            "Settings list all 14 appearance names in order and select the current theme");
    }

    private static void VerifyPalette(MainWindow win,Appearance theme)
    {
        static double Luminance(string key)
        {
            var c=((SolidColorBrush)Theme.Get(key)).Color;
            return .2126*c.ScR+.7152*c.ScG+.0722*c.ScB;
        }
        static bool Readable(string foreground,string background)
        {
            var a=Luminance(foreground);var b=Luminance(background);
            return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05)>=4.5;
        }
        static bool Is(string key,string color)=>Theme.Get(key)==Theme.Brush(color);
        var logo=((Border)win.FindName("MastermindLogo")).Background;
        Test(logo==Theme.Get("Logo") && win.Foreground==Theme.Get("Ink") && win.Background==Theme.Get("Panel") &&
            Readable("Ink","Panel") && Readable("StaticInk","Rail") && Readable("Muted","Panel") &&
            Readable("CanvasInk","CanvasPaper") && Readable("CanvasMuted","CanvasPaper") &&
            Readable("Accent","Wash") && Readable("ActionInk","Action") &&
            Readable("EditableInk","EditableFill") && Readable("StaticInk","StaticFill"),
            $"{theme} updates the window and logo, with readable board, sidebar, toolbar and field colors");
        var matches=theme switch
        {
            Appearance.CherryChocolate=>Is("CanvasPaper","#201D20") && Is("Panel","#292427") && Is("Logo","#A03750"),
            Appearance.Midnight=>Is("CanvasPaper","#111A2C") && Is("Logo","#2857A2"),
            Appearance.Blackboard=>Is("CanvasPaper","#0C3027") && Is("Panel","#B38B54") && Is("Rail","#B38B54") && Is("Logo","#14604D"),
            Appearance.Corporate=>Is("Logo","#17385B") && Is("Accent","#17385B"),
            Appearance.Glass=>Is("CanvasPaper","#DEFFFE") && Is("Panel","#EBEDED"),
            Appearance.Galaxy=>Is("CanvasPaper","#03082B") && Is("Panel","#2D234D") && Is("Ink","#FBF2FF") &&
                logo is LinearGradientBrush g && g.StartPoint.Y<g.EndPoint.Y && g.GradientStops[1].Offset==.5,
            Appearance.Emerald=>Is("CanvasPaper","#0C3027") && Is("Panel","#143E34") && Is("Ink","#DDFCD9"),
            Appearance.Bubblegum=>Theme.Get("CanvasPaper")==Theme.Get("Panel") && Is("Logo","#BC276C"),
            Appearance.Lavender=>Is("CanvasPaper",Theme.For(Appearance.Paper).Board) && Is("Logo","#63359C"),
            _=>Is("CanvasPaper",Theme.For(theme).Board) && Is("Logo",Theme.For(theme).Action)
        };
        Test(matches,$"{theme} board and logo use the intended palette");
    }
}
