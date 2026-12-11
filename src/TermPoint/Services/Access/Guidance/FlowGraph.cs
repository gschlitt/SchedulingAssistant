namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// A small max-flow network (Dinic) over integer capacities, with the residual-graph queries the guidance finders
/// need: reachability, reverse reachability (both able to avoid given nodes), strongly connected components, and the
/// flow on an edge. Not thread-safe; built, solved and queried by one caller.
/// </summary>
internal sealed class FlowGraph
{
    /// <summary>Capacity of an edge that never limits the flow.</summary>
    public const long Unbounded = long.MaxValue / 4;

    private readonly List<int>[] _edgesOf;
    private readonly List<int> _to = [];
    private readonly List<long> _capacity = [];
    private int[] _level = [];
    private int[] _next = [];

    /// <summary>Creates a network of <paramref name="nodes"/> nodes and no edges.</summary>
    /// <param name="nodes">The node count.</param>
    public FlowGraph(int nodes)
    {
        _edgesOf = new List<int>[nodes];
        for (int i = 0; i < nodes; i++) _edgesOf[i] = [];
    }

    /// <summary>Adds an edge and its zero-capacity reverse (edge <c>e</c>'s reverse is <c>e ^ 1</c>).</summary>
    /// <param name="from">The tail node.</param>
    /// <param name="to">The head node.</param>
    /// <param name="capacity">The capacity.</param>
    /// <returns>The new edge's index, for <see cref="FlowOn"/>.</returns>
    public int AddEdge(int from, int to, long capacity)
    {
        int edge = _to.Count;
        _edgesOf[from].Add(edge); _to.Add(to); _capacity.Add(capacity);
        _edgesOf[to].Add(edge + 1); _to.Add(from); _capacity.Add(0);
        return edge;
    }

    /// <summary>The flow an edge carries now (what its reverse edge can give back).</summary>
    /// <param name="edge">An index returned by <see cref="AddEdge"/>.</param>
    /// <returns>The flow, zero before <see cref="MaxFlow"/> has run.</returns>
    public long FlowOn(int edge) => _capacity[edge ^ 1];

    /// <summary>The maximum flow from source to sink; the residual capacities are left for the residual queries.</summary>
    /// <param name="source">The source node.</param>
    /// <param name="sink">The sink node.</param>
    /// <returns>The flow value.</returns>
    public long MaxFlow(int source, int sink)
    {
        long total = 0;
        while (BuildLevels(source, sink))
        {
            _next = new int[_edgesOf.Length];
            long pushed;
            while ((pushed = Push(source, sink, Unbounded)) > 0) total += pushed;
        }
        return total;
    }

    /// <summary>
    /// The nodes reachable from a node through edges with capacity left, never entering a blocked node.
    /// </summary>
    /// <param name="source">The start node.</param>
    /// <param name="blocked">Nodes that are neither entered nor passed through; null for none.</param>
    /// <returns>For each node, whether it is reachable (the start always is).</returns>
    public bool[] ReachableFrom(int source, IReadOnlyCollection<int>? blocked = null)
    {
        var seen = new bool[_edgesOf.Length];
        var stack = new Stack<int>();
        seen[source] = true;
        stack.Push(source);
        while (stack.Count > 0)
        {
            int u = stack.Pop();
            foreach (int e in _edgesOf[u])
            {
                int v = _to[e];
                if (_capacity[e] > 0 && !seen[v] && (blocked is null || !blocked.Contains(v))) { seen[v] = true; stack.Push(v); }
            }
        }
        return seen;
    }

    /// <summary>
    /// The nodes that can reach a node through edges with capacity left, never passing through a blocked node.
    /// </summary>
    /// <param name="target">The node to reach.</param>
    /// <param name="blocked">Nodes that are neither entered nor passed through; null for none.</param>
    /// <returns>For each node, whether it can reach the target (the target always can).</returns>
    public bool[] CanReach(int target, IReadOnlyCollection<int>? blocked = null)
    {
        var seen = new bool[_edgesOf.Length];
        var stack = new Stack<int>();
        seen[target] = true;
        stack.Push(target);
        while (stack.Count > 0)
        {
            int v = stack.Pop();
            foreach (int e in _edgesOf[v])
            {
                // e runs v -> w, so e ^ 1 runs w -> v: w reaches v when that edge has capacity left.
                int w = _to[e];
                if (_capacity[e ^ 1] > 0 && !seen[w] && (blocked is null || !blocked.Contains(w))) { seen[w] = true; stack.Push(w); }
            }
        }
        return seen;
    }

    /// <summary>
    /// The strongly connected components of the residual graph (edges with capacity left), by an iterative Tarjan.
    /// </summary>
    /// <returns>For each node, its component number; two nodes share a number exactly when each can reach the other.</returns>
    public int[] StronglyConnected()
    {
        int n = _edgesOf.Length;
        var index = new int[n];
        var low = new int[n];
        var component = new int[n];
        var onStack = new bool[n];
        Array.Fill(index, -1);
        Array.Fill(component, -1);
        var stack = new Stack<int>();
        var calls = new Stack<(int Node, int Edge)>();
        int counter = 0, components = 0;
        for (int root = 0; root < n; root++)
        {
            if (index[root] >= 0) continue;
            index[root] = low[root] = counter++;
            stack.Push(root);
            onStack[root] = true;
            calls.Push((root, 0));
            while (calls.Count > 0)
            {
                var (u, next) = calls.Pop();
                if (next < _edgesOf[u].Count)
                {
                    calls.Push((u, next + 1));
                    int e = _edgesOf[u][next];
                    if (_capacity[e] <= 0) continue;
                    int v = _to[e];
                    if (index[v] < 0)
                    {
                        index[v] = low[v] = counter++;
                        stack.Push(v);
                        onStack[v] = true;
                        calls.Push((v, 0));
                    }
                    else if (onStack[v]) low[u] = Math.Min(low[u], index[v]);
                }
                else
                {
                    if (low[u] == index[u])
                    {
                        int w;
                        do { w = stack.Pop(); onStack[w] = false; component[w] = components; } while (w != u);
                        components++;
                    }
                    if (calls.Count > 0)
                    {
                        int parent = calls.Peek().Node;
                        low[parent] = Math.Min(low[parent], low[u]);
                    }
                }
            }
        }
        return component;
    }

    /// <summary>Breadth-first levels over edges with capacity left; whether the sink is reached.</summary>
    private bool BuildLevels(int source, int sink)
    {
        _level = new int[_edgesOf.Length];
        Array.Fill(_level, -1);
        _level[source] = 0;
        var queue = new Queue<int>();
        queue.Enqueue(source);
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            foreach (int e in _edgesOf[u])
                if (_capacity[e] > 0 && _level[_to[e]] < 0) { _level[_to[e]] = _level[u] + 1; queue.Enqueue(_to[e]); }
        }
        return _level[sink] >= 0;
    }

    /// <summary>Pushes up to <paramref name="limit"/> along one level-increasing path.</summary>
    private long Push(int u, int sink, long limit)
    {
        if (u == sink) return limit;
        for (; _next[u] < _edgesOf[u].Count; _next[u]++)
        {
            int e = _edgesOf[u][_next[u]];
            int v = _to[e];
            if (_capacity[e] <= 0 || _level[v] != _level[u] + 1) continue;
            long pushed = Push(v, sink, Math.Min(limit, _capacity[e]));
            if (pushed > 0)
            {
                _capacity[e] -= pushed;
                _capacity[e ^ 1] += pushed;
                return pushed;
            }
        }
        return 0;
    }
}
