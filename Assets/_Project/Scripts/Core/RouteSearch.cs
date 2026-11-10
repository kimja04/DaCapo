using System.Collections.Generic;
namespace Dacapo
{
    public enum Reachability { Unknown, Solvable, Impossible }
    /// <summary>실제 PuzzleState 규칙으로 정확한 박 도착을 탐색. 한도 초과는 불가능이 아닌 미확정이다.</summary>
    public sealed class RouteSearch
    {
        readonly Stack<PuzzleState> open=new Stack<PuzzleState>();
        readonly HashSet<string> seen=new HashSet<string>();
        readonly int maxNodes;
        public Reachability Result { get; private set; }=Reachability.Unknown;
        public bool Done { get; private set; }
        public int Nodes { get; private set; }
        public RouteSearch(PuzzleState state,int maxNodes) { open.Push(state.CopyForSearch());this.maxNodes=maxNodes; }
        public void Step(int budget=128)
        {
            while(!Done && budget-->0)
            {
                if(open.Count==0){Result=Reachability.Impossible;Done=true;break;}
                if(Nodes>=maxNodes){Done=true;break;}
                var s=open.Pop();Nodes++;
                if(s.Status==Outcome.Success){Result=Reachability.Solvable;Done=true;break;}
                if(s.Status!=Outcome.Playing || !seen.Add(s.SearchKey()))continue;
                for(int d=3;d>=0;d--)
                {
                    var next=s.CopyForSearch();
                    if(next.TryMove((Direction)d)==MoveResult.Moved)open.Push(next);
                }
            }
        }
    }
}
