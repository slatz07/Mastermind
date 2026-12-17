using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Mastermind.App;

public partial class MainWindow
{
    private const string NumberHint="Enter a whole number from −2,147,483,648 to 2,147,483,647.";
    private Card? editingBubble;
    private static bool ValidBubbleNumber(string value)=>
        int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out _);

    private void BeginNumberEdit(Card card)
    {
        if(Surface.Tool==BoardTool.NumberBubble)SetTool(BoardTool.Hand);
        if(OutlinePanel.IsVisible)ToggleOutline();
        if(!Surface.IsCardVisible(card) || !Surface.Viewport.Contains(card.Bounds.Center))Surface.FocusCard(card);
        editingBubble=card;
        BubbleEditor.Text=card.Title;
        BubbleEditor.Visibility=Visibility.Visible;
        PositionNumberEditor();
        BubbleEditor.Focus();BubbleEditor.SelectAll();
    }

    private void BubbleTextChanged(object sender,TextChangedEventArgs e)=>PositionNumberEditor();

    private void PositionNumberEditor()
    {
        if(editingBubble is not Card card)return;
        if(!vm.Board.Cards.Contains(card) || !Surface.IsCardVisible(card)){EndNumberEdit(false);return;}
        var camera=vm.Board.Camera;
        var center=camera.ToScreen(card.Bounds.Center);
        var font=Math.Clamp(card.Width*camera.Zoom*.45,16,32);
        var width=Math.Max(54,22+font*.7*BubbleEditor.Text.Length);
        var height=font*1.5+10;
        BubbleEditor.FontSize=font;BubbleEditor.Width=width;BubbleEditor.Height=height;
        BubbleEditor.Margin=new(Math.Clamp(center.X-width/2,0,Math.Max(0,Surface.ActualWidth-width)),
            Math.Clamp(center.Y-height/2,0,Math.Max(0,Surface.ActualHeight-height)),0,0);
    }

    private void BubbleLostFocus(object sender,KeyboardFocusChangedEventArgs e)
    {
        if(!EndNumberEdit(true))EndNumberEdit(false);
    }

    internal bool EndNumberEdit(bool save)
    {
        if(editingBubble is not Card card)return true;
        var value=BubbleEditor.Text.Trim();
        if(save && !ValidBubbleNumber(value))
        {
            Notice(NumberHint);BubbleEditor.SelectAll();return false;
        }
        editingBubble=null;BubbleEditor.Visibility=Visibility.Collapsed;
        if(save && value!=card.Title && vm.Board.Cards.Contains(card))
            vm.Edit("Edit number bubble",_=>card.Title=value);
        return true;
    }
}
