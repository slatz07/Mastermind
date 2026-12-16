using System.Windows;
using System.Windows.Media;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static void VerifyTextCards(BoardSurface surface)
    {
        var card=new Card{Kind=CardKind.Text,Title="Key points",Body="First and last",FontSize=20,FontColor="#1B4332",X=-40,Y=60};
        double Draw(double width,double height)
        {
            card.Width=width;card.Height=height;
            var drawing=new DrawingGroup();
            double scale;
            using(var dc=drawing.Open())scale=surface.DrawTextCard(dc,card);
            if(!new Rect(card.X,card.Y,width,height).Contains(drawing.Bounds))
                throw new InvalidOperationException("Text card content exceeded the card bounds.");
            return scale;
        }
        Test(Draw(260,158)==1 && Draw(130,79)==.5 && Draw(520,316)==1 && card.FontSize==20,
            "Text scales proportionally and recovers its configured size after a resize");
        card.Title="Long heading across multiple lines";
        card.Body="Line one\n\n"+new string('W',120)+"\nLast line";
        var small=Draw(104,64);
        Test(small>0 && small<.4 && Draw(420,260)>small && card.Body.EndsWith("Last line"),
            "Wrapped headings, long words and multiple paragraphs stay inside a small text card");
        card.Body="";
        Test(Draw(104,64)>0,"Text cards also fit a title with an empty body");
    }
}
