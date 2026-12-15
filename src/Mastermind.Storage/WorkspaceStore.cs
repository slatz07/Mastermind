using Microsoft.Data.Sqlite;
using Mastermind.Core;

namespace Mastermind.Storage;

public sealed class WorkspaceStore
{
    private record Row(string Kind,Guid Id,Guid? Owner,int Ordinal,string Data);
    private record Header(Guid ActiveBoard,Preferences Settings);
    private record NodeRecord(Guid Id,Guid? Parent,NodeKind Kind,string Name,bool Expanded,Camera? Camera,List<SlidePath>? Paths,int NextBubble=1);
    private readonly string connectionString;
    private readonly object gate=new();
    private Dictionary<(string,Guid),Row> previous=[];
    private long revision;
    public WorkspaceStore(string directory)
    {
        Directory.CreateDirectory(directory);
        SQLitePCL.Batteries_V2.Init();
        connectionString=new SqliteConnectionStringBuilder { DataSource=Path.Combine(directory,"mastermind.db"),Pooling=false }.ToString();
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="PRAGMA user_version";var version=Convert.ToInt32(command.ExecuteScalar());
        if(version>1)throw new InvalidDataException("This workspace was saved by a newer version of Mastermind.");
        command.CommandText="PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;";command.ExecuteNonQuery();
        if(version==0)
        {
            using var tx=db.BeginTransaction();command.Transaction=tx;
            command.CommandText="""
                CREATE TABLE IF NOT EXISTS records(kind TEXT NOT NULL,id TEXT NOT NULL,owner TEXT,ordinal INTEGER NOT NULL,data TEXT NOT NULL,PRIMARY KEY(kind,id));
                CREATE INDEX IF NOT EXISTS idx_records_owner ON records(owner,kind);
                CREATE TABLE IF NOT EXISTS state(id INTEGER PRIMARY KEY CHECK(id=1), revision INTEGER NOT NULL);
                INSERT OR IGNORE INTO state VALUES(1,0);
                PRAGMA user_version=1;
                """;
            command.ExecuteNonQuery();tx.Commit();
        }
    }
    private SqliteConnection Open(){var c=new SqliteConnection(connectionString);c.Open();return c;}
    public Workspace? Load()
    {
        lock(gate)
        {
            using var db=Open();using var tx=db.BeginTransaction();using var query=db.CreateCommand();query.Transaction=tx;
            query.CommandText="SELECT revision FROM state WHERE id=1";revision=Convert.ToInt64(query.ExecuteScalar());
            query.CommandText="SELECT kind,id,owner,ordinal,data FROM records ORDER BY ordinal";
            var rows=new List<Row>();
            using(var reader=query.ExecuteReader())while(reader.Read())
                rows.Add(new(reader.GetString(0),Guid.Parse(reader.GetString(1)),reader.IsDBNull(2)?null:Guid.Parse(reader.GetString(2)),reader.GetInt32(3),reader.GetString(4)));
            tx.Commit();
            previous=rows.ToDictionary(r=>(r.Kind,r.Id));
            if(rows.Count==0)return null;
            var header=Codec.Read<Header>(rows.Single(r=>r.Kind=="workspace").Data);
            var w=new Workspace { ActiveBoard=header.ActiveBoard,Settings=header.Settings };
            foreach(var r in rows.Where(r=>r.Kind=="node"))
            {
                var n=Codec.Read<NodeRecord>(r.Data);
                w.Nodes.Add(new Node { Id=n.Id,Parent=n.Parent,Kind=n.Kind,Name=n.Name,Expanded=n.Expanded,Board=n.Camera==null?null:new Board{Camera=n.Camera,Paths=n.Paths??[],NextBubble=n.NextBubble} });
            }
            var owners=w.Nodes.ToDictionary(n=>n.Id);
            foreach(var r in rows)
            {
                switch(r.Kind)
                {
                    case "card": owners[r.Owner!.Value].Board!.Cards.Add(Codec.Read<Card>(r.Data));break;
                    case "string": owners[r.Owner!.Value].Board!.Threads.Add(Codec.Read<ThreadLink>(r.Data));break;
                    case "source": w.Sources.Add(Codec.Read<DeckSource>(r.Data));break;
                }
            }
            WorkspaceOps.Validate(w);return w;
        }
    }
    private static IEnumerable<Row> Rows(Workspace w)
    {
        yield return new("workspace",Guid.Empty,null,0,Codec.Write(new Header(w.ActiveBoard,w.Settings)));
        int nIndex=0;
        foreach(var n in w.Nodes)
        {
            yield return new("node",n.Id,n.Parent,nIndex++,Codec.Write(new NodeRecord(n.Id,n.Parent,n.Kind,n.Name,n.Expanded,n.Board?.Camera,n.Board?.Paths,n.Board?.NextBubble??1)));
            if(n.Board is not Board b)continue;
            for(int i=0;i<b.Cards.Count;i++)yield return new("card",b.Cards[i].Id,n.Id,i,Codec.Write(b.Cards[i]));
            for(int i=0;i<b.Threads.Count;i++)yield return new("string",b.Threads[i].Id,n.Id,i,Codec.Write(b.Threads[i]));
        }
        int sourceIndex=0;foreach(var source in w.Sources)yield return new("source",source.Id,null,sourceIndex++,Codec.Write(source));
    }
    public void Save(Workspace w)
    {
        WorkspaceOps.Validate(w);
        var next=Rows(w).ToDictionary(r=>(r.Kind,r.Id));
        lock(gate)
        {
            using var db=Open();using var tx=db.BeginTransaction();using var command=db.CreateCommand();command.Transaction=tx;
            command.CommandText="UPDATE state SET revision=revision+1 WHERE id=1 AND revision=$r";command.Parameters.AddWithValue("$r",revision);
            if(command.ExecuteNonQuery()!=1)throw new IOException("Another Mastermind session changed this workspace. Reopen it before saving again.");
            foreach(var pair in previous.Keys.Except(next.Keys))
            {
                command.Parameters.Clear();command.CommandText="DELETE FROM records WHERE kind=$k AND id=$i";
                command.Parameters.AddWithValue("$k",pair.Item1);command.Parameters.AddWithValue("$i",pair.Item2.ToString());command.ExecuteNonQuery();
            }
            command.CommandText="INSERT OR REPLACE INTO records(kind,id,owner,ordinal,data) VALUES($k,$i,$o,$n,$v)";
            foreach(var (key,row) in next)
            {
                if(previous.TryGetValue(key,out var old)&&old==row)continue;
                command.Parameters.Clear();command.Parameters.AddWithValue("$k",row.Kind);command.Parameters.AddWithValue("$i",row.Id.ToString());
                command.Parameters.AddWithValue("$o",(object?)row.Owner?.ToString()??DBNull.Value);command.Parameters.AddWithValue("$n",row.Ordinal);command.Parameters.AddWithValue("$v",row.Data);
                command.ExecuteNonQuery();
            }
            tx.Commit();previous=next;revision++;
        }
    }
}
