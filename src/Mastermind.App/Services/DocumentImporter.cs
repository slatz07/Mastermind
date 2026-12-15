using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mastermind.App;

internal static class DocumentImporter
{
    public static Task<List<Card>> ReadAsync(string file,IAssetVault vault,IProgress<string>? progress=null,CancellationToken token=default)
    {
        // Both desktop Word and WPF pagination require a single-threaded apartment.
        var completion=new TaskCompletionSource<List<Card>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker=new Thread(()=>{
            try { completion.SetResult(Read(file,vault,progress,token)); }
            catch(OperationCanceledException){completion.SetCanceled(token);}
            catch(Exception error){completion.SetException(error);}
        }){Name="Mastermind document import",IsBackground=true};
        worker.SetApartmentState(ApartmentState.STA);worker.Start();
        return completion.Task;
    }

    private static List<Card> Read(string file,IAssetVault vault,IProgress<string>? progress,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var extension=Path.GetExtension(file).ToLowerInvariant();
        if(extension is not (".pdf" or ".docx" or ".txt"))throw new InvalidDataException("Choose a PDF, DOCX or TXT file.");
        var source=vault.Put(file);
        var input=vault.Resolve(source);
        var pages=new List<Card>();
        var comments=new Dictionary<int,List<string>>();
        void Add(int number,BitmapSource bitmap,string asset)
        {
            var aspect=(double)bitmap.PixelWidth/bitmap.PixelHeight;
            pages.Add(new Card{
                Kind=CardKind.Slide,FileName=Path.GetFileName(file),SlideNumber=number,
                Title=Path.GetFileNameWithoutExtension(file)+" · "+number,
                Aspect=aspect,Width=290,Height=290/aspect+36,Asset=asset,Thumbnail=Images.StoreThumbnail(bitmap,vault),
                Page=new(source,comments.TryGetValue(number,out var notes)?notes.ToArray():[])
            });
        }
        var temp=Directory.CreateTempSubdirectory("Mastermind-pages-");
        try
        {
            if(extension==".txt")
            {
                TextPages(input,(n,page)=>Add(n,page,Images.StorePng(page,vault)),progress,token);
            }
            else
            {
                string pdf=input;
                if(extension==".docx")
                {
                    progress?.Report("Paginating with Microsoft Word…");
                    var copy=Path.Combine(temp.FullName,"input.docx");File.Copy(input,copy);
                    pdf=Path.Combine(temp.FullName,"pages.pdf");
                    WordPages(copy,pdf,comments,token);
                }
                PdfSlideRenderer.ReadPages(pdf,Path.Combine(temp.FullName,"page.png"),
                    (n,image)=>Add(n,Images.Read(image),vault.Put(image)),progress,token);
            }
            token.ThrowIfCancellationRequested();
            return pages;
        }
        finally {temp.Delete(true);}
    }

    private static void TextPages(string input,Action<int,BitmapSource> receive,IProgress<string>? progress,CancellationToken token)
    {
        var text=File.ReadAllText(input);
        if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("The text file is empty.");
        var doc=new FlowDocument(new Paragraph(new Run(text)){Margin=new(0)})
        {
            FontFamily=new FontFamily("Segoe UI"),FontSize=18,LineHeight=27,TextAlignment=TextAlignment.Left,
            Foreground=Brushes.Black,Background=Brushes.White,PagePadding=new(48),ColumnWidth=816
        };
        var paginator=((IDocumentPaginatorSource)doc).DocumentPaginator;
        paginator.PageSize=new Size(816,1056);
        for(int index=0;;index++)
        {
            token.ThrowIfCancellationRequested();
            using var page=paginator.GetPage(index);
            if(page==System.Windows.Documents.DocumentPage.Missing)break;
            progress?.Report($"Formatting text page {index+1}…");
            var bitmap=new RenderTargetBitmap(1632,2112,192,192,PixelFormats.Pbgra32);
            bitmap.Render(page.Visual);bitmap.Freeze();receive(index+1,bitmap);
            if(paginator.IsPageCountValid && paginator.PageCount<=index+1)break;
        }
    }

    private static void Release(object? o){if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}

    private static void WordPages(string copy,string pdf,Dictionary<int,List<string>> pages,CancellationToken token)
    {
        var type=Type.GetTypeFromProgID("Word.Application")??throw new InvalidOperationException(
            "DOCX pagination needs desktop Microsoft Word. Install Word or import a PDF copy.");
        dynamic? word=null,documents=null,doc=null,comments=null;
        try
        {
            word=Activator.CreateInstance(type)!;
            word.Visible=false;word.DisplayAlerts=0;word.AutomationSecurity=3;
            documents=word.Documents;
            doc=documents.Open(FileName:copy,ConfirmConversions:false,ReadOnly:true,AddToRecentFiles:false,Visible:false,
                PasswordDocument:"",NoEncodingDialog:true);
            token.ThrowIfCancellationRequested();
            doc.Repaginate();
            // Export final page content without comment balloons. Use physical page
            // numbers so a section restarting its printed numbering stays aligned.
            doc.ExportAsFixedFormat(OutputFileName:pdf,ExportFormat:17,OpenAfterExport:false,Item:0);
            comments=doc.Comments;
            for(int i=1;i<=(int)comments.Count;i++)
            {
                token.ThrowIfCancellationRequested();
                dynamic? comment=null,scope=null,body=null;
                try
                {
                    comment=comments.Item(i);scope=comment.Scope;body=comment.Range;
                    var note=((string)comment.Author).Trim()+" — "+((string)body.Text).ReplaceLineEndings().Trim();
                    int last=scope.Information[3]; // wdActiveEndPageNumber
                    scope.Collapse(1); // wdCollapseStart on this range only
                    int first=scope.Information[3];
                    for(int page=first;page<=last;page++)
                    {
                        if(!pages.TryGetValue(page,out var list))pages[page]=list=[];
                        list.Add(note);
                    }
                }
                finally {Release(body);Release(scope);Release(comment);}
            }
        }
        catch(COMException ex)
        {
            throw new InvalidOperationException("Word could not paginate this document. Check that it opens in desktop Word and is not password protected. "+ex.Message,ex);
        }
        finally
        {
            try {if(doc!=null)doc.Close(SaveChanges:0);}
            finally
            {
                Release(comments);Release(doc);Release(documents);
                try {if(word!=null)word.Quit(SaveChanges:0);}
                finally {Release(word);}
            }
        }
    }
}
