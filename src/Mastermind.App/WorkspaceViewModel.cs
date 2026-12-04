using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;

namespace Mastermind.App;

public sealed class WorkspaceViewModel : INotifyPropertyChanged
{
    private readonly WorkspaceStore store;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(480)};
    private readonly SemaphoreSlim saves=new(1,1);
    private int generation;
    private int saved;
    private string status="Saved locally";
    public History History {get;private set;}
    public Workspace State=>History.State;
    public Board Board=>State.Board;
    public IAssetVault Vault{get;}
    public ImportService Importer{get;}
    public string BoardName=>State.Active.Name;
    public string Breadcrumb=>string.Join("   /   ",WorkspaceOps.Ancestors(State,State.Active).Skip(1).Reverse().Select(n=>n.Name)).ToUpperInvariant();
    public string Summary=>$"{Board.Cards.Count(c=>c.Kind!=CardKind.Group)} cards    ·    {Board.Threads.Count} strings";
    public string Status{get=>status;private set{status=value;Notify();}}
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? SceneChanged;
    public event Action<Exception>? SaveError;
    public WorkspaceViewModel(Workspace state,WorkspaceStore repository,IAssetVault assets,ImportService importer)
    {
        store=repository;Vault=assets;Importer=importer;History=new(state);History.Changed+=Changed;
        timer.Tick+=async (_,_)=>{timer.Stop();try{await FlushAsync();}catch(Exception e){Status="Save failed";SaveError?.Invoke(e);}};
    }
    public void Edit(string name,Action<Workspace> action)=>History.Edit(name,action);
    public void Replace(Workspace w)
    {
        WorkspaceOps.Validate(w);History.Changed-=Changed;History=new(w);History.Changed+=Changed;Changed();
    }
    public void Navigate(Guid id)
    {
        if(!State.Nodes.Any(n=>n.Id==id&&n.Board!=null))return;
        State.ActiveBoard=id;Changed();
    }
    public void Changed()
    {
        Notify(nameof(BoardName));Notify(nameof(Breadcrumb));Notify(nameof(Summary));Dirty();SceneChanged?.Invoke();
    }
    public void Dirty()
    {
        generation++;Status="Saving…";timer.Stop();timer.Start();
    }
    public async Task FlushAsync()
    {
        await saves.WaitAsync();
        try
        {
            if(saved==generation)return;
            var version=generation;var snapshot=Codec.Write(State);
            await Task.Run(()=>store.Save(Codec.Read<Workspace>(snapshot)));
            saved=version;if(saved==generation)Status="Saved locally";
        }
        finally {saves.Release();}
    }
    public async Task RestoreAsync(Workspace restored)
    {
        await saves.WaitAsync();
        try
        {
            await Task.Run(()=>store.Save(restored));
            Replace(restored);
            saved=generation;
            Status="Saved locally";
        }
        finally {saves.Release();}
    }
    private void Notify([CallerMemberName]string? property=null)=>PropertyChanged?.Invoke(this,new(property));
}
