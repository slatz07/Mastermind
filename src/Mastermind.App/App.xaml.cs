using System.Windows;
using System.Windows.Threading;

namespace Mastermind.App;
public partial class App:Application
{
    private string logPath="";
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mastermind");
        int arg=Array.IndexOf(e.Args,"--workspace");if(arg>=0&&arg+1<e.Args.Length)root=Path.GetFullPath(e.Args[arg+1]);
        try
        {
            Directory.CreateDirectory(root);logPath=Path.Combine(root,"mastermind.log");
            DispatcherUnhandledException+=(_,ev)=>{Log(ev.Exception);MessageBox.Show(ev.Exception.Message,"Mastermind",MessageBoxButton.OK,MessageBoxImage.Warning);ev.Handled=true;};
            var vault=new AssetVault(Path.Combine(root,"assets"));var store=new WorkspaceStore(root);var importer=new ImportService(vault,[new EmbeddedImageRenderer(),new OfficeRenderer()],Images.Thumbnail);
            var state=store.Load();if(state==null){state=await Demo.CreateAsync(importer);store.Save(state);}
            Theme.Apply(state.Settings.Theme);var vm=new WorkspaceViewModel(state,store,vault,importer);var win=new MainWindow(vm);
            MainWindow=win;ShutdownMode=ShutdownMode.OnMainWindowClose;win.Show();
        }
        catch(Exception ex){Log(ex);MessageBox.Show(ex.Message,"Mastermind could not open the workspace",MessageBoxButton.OK,MessageBoxImage.Error);Shutdown(1);}
    }
    internal void Log(Exception ex)
    {
        try
        {
            if(string.IsNullOrEmpty(logPath))return;
            if(File.Exists(logPath)&&new FileInfo(logPath).Length>1024*1024)File.Move(logPath,logPath+".old",true);
            File.AppendAllText(logPath,$"{DateTime.UtcNow:O}   {ex}\n");
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
