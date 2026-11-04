namespace WorldExecuteMe.Compiler;

//! the world model: persistent layers with structural truths.
//! each scope owns a parent pointer plus a diff of its own truths, removals,
//! isolation, fusions, and permanents. lookup walks up; a removal in a child
//! shadows the parent without mutating it. promotion writes into the nearest
//! open ancestor.
public sealed class World
{
    private readonly List<Layer> allLayers = [];
    private readonly List<Layer> stack = [];
    private readonly Layer root;
    private Layer current;

    public World()
    {
        root = NewLayer("root", LayerKind.Root, null, register: true);
        current = root;
    }

    private Layer NewLayer(string label, LayerKind kind, Layer? parent, bool register)
    {
        var layer = new Layer(label, kind, parent ?? current);
        if (register)
        {
            allLayers.Add(layer);
        }
        return layer;
    }

    private void Enter(string label, LayerKind kind, bool register = true)
    {
        var layer = NewLayer(label, kind, current, register);
        stack.Add(current);
        current = layer;
    }

    public void EnterClaim(string label) => Enter(label, LayerKind.Claim);
    public void EnterIf(string label) => Enter(label, LayerKind.If);
    public void EnterUntil(string label) => Enter(label, LayerKind.Until);
    public void EnterFunction(string label) => Enter(label, LayerKind.Function);

    //! a loop pass is a real scope for conflicts and errors, but it is not a
    //! branch the debugger should list one thousand times. keep it out of the
    //! layer history; its truths merge into the loop layer instead. the pass
    //! may override the loop layer's own state, because the later pass wins.
    public void EnterIteration(string label, Layer loopLayer)
    {
        Enter(label, LayerKind.Iteration, register: false);
        current.OverrideLayer = loopLayer;
    }

    public Layer ExitCurrent()
    {
        var exited = current;
        current = stack.Count > 0 ? stack[^1] : root;
        if (stack.Count > 0)
        {
            stack.RemoveAt(stack.Count - 1);
        }
        return exited;
    }

    public Layer Current => current;
    public Layer Root => root;
    public IReadOnlyList<Layer> AllLayers => allLayers;

    public bool IsProven(string key) => FindTruth(key) is not null;

    public bool Holds(SimpleClaim simple)
    {
        var key = ClaimKey.Of(new Claim(false, [new ClaimPart(LogicOp.And, simple)]));
        return FindTruth(key) is not null;
    }

    public Truth? FindTruth(string key) => FindTruthFrom(current, key);

    //! direct lookup first, then one fusion hop. a fused identity can use the
    //! other's properties without either identity becoming the other.
    public Truth? FindTruthFrom(Layer start, string key)
    {
        var direct = FindDirectTruth(start, key);
        if (direct is not null)
        {
            return direct;
        }

        //! a local removal is final for this key: do not resurrect it through a
        //! fused identity.
        if (IsShadowed(start, key))
        {
            return null;
        }

        var space = key.IndexOf(' ');
        if (space <= 0)
        {
            return null;
        }

        var subject = key[..space];
        var rest = key[space..];

        for (var layer = start; layer is not null; layer = layer.Parent)
        {
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }

            foreach (var (a, b) in layer.Fusions)
            {
                var alias = subject == a ? b : subject == b ? a : null;
                if (alias is null)
                {
                    continue;
                }

                var found = FindDirectTruth(start, alias + rest);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static Truth? FindDirectTruth(Layer start, string key)
    {
        for (var layer = start; layer is not null; layer = layer.Parent)
        {
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }

            //! a child removal shadows the parent for this scope only.
            if (layer.Removed.Contains(key))
            {
                return null;
            }

            var found = layer.Own.FirstOrDefault(t => t.Key == key);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static bool IsShadowed(Layer start, string key)
    {
        for (var layer = start; layer is not null; layer = layer.Parent)
        {
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }

            if (layer.Removed.Contains(key))
            {
                return true;
            }

            if (layer.Own.Any(t => t.Key == key))
            {
                return false;
            }
        }

        return false;
    }

    private static Truth? FindDirectTruthWithLayer(Layer start, string key, out Layer? holder)
    {
        for (var layer = start; layer is not null; layer = layer.Parent)
        {
            holder = layer;
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }

            if (layer.Removed.Contains(key))
            {
                holder = null;
                return null;
            }

            var found = layer.Own.FirstOrDefault(t => t.Key == key);
            if (found is not null)
            {
                return found;
            }
        }

        holder = null;
        return null;
    }

    public bool AddTruth(Truth truth)
    {
        if (current.Own.Any(t => t.Key == truth.Key))
        {
            return true;
        }

        var counterpart = ClaimKey.NegateKey(truth.Key);
        var found = FindDirectTruthWithLayer(current, counterpart, out var holder);
        if (found is not null)
        {
            //! a later loop pass may replace the loop's own earlier result.
            if (holder is null || !ReferenceEquals(holder, current.OverrideLayer))
            {
                current.Status = LayerStatus.Disproven;
                return false;
            }
        }

        current.Removed.Remove(truth.Key);
        current.Own.Add(truth);
        return true;
    }

    //! removal is local: a truth owned here disappears, an inherited truth is
    //! shadowed by a tombstone here. the parent is never mutated.
    public bool RemoveTruth(string key)
    {
        var truth = FindDirectTruthWithLayer(current, key, out var holder);
        if (truth is null || holder is null)
        {
            return false;
        }

        if (ReferenceEquals(holder, current))
        {
            holder.Own.Remove(truth);
        }
        else
        {
            current.Removed.Add(key);
        }
        return true;
    }

    public void MarkIsolated(string entity) => current.Isolated.Add(entity);

    public bool IsIsolated(string entity)
    {
        for (var layer = current; layer is not null; layer = layer.Parent)
        {
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }
            if (layer.Isolated.Contains(entity))
            {
                return true;
            }
        }
        return false;
    }

    public void Fuse(string a, string b) => current.Fusions.Add((a, b));

    public bool AreFused(string a, string b)
    {
        for (var layer = current; layer is not null; layer = layer.Parent)
        {
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }
            if (layer.Fusions.Any(f => (f.Item1 == a && f.Item2 == b) || (f.Item1 == b && f.Item2 == a)))
            {
                return true;
            }
        }
        return false;
    }

    //! a proof settles at the nearest open ancestor. premises assumed by an
    //! `if` are not proofs and do not travel; everything else does.
    public void Promote(Layer from)
    {
        if (from.Parent is null)
        {
            return;
        }

        var target = FindPromotionTarget(from.Parent);
        if (target is null)
        {
            return;
        }

        foreach (var truth in from.Own)
        {
            if (from.Premises.Contains(truth.Key))
            {
                continue;
            }

            if (FindDirectTruth(target, truth.Key) is not null)
            {
                continue;
            }

            var counterpart = ClaimKey.NegateKey(truth.Key);
            if (FindTruthFrom(target, counterpart) is not null)
            {
                target.Status = LayerStatus.Disproven;
                return;
            }

            target.Removed.Remove(truth.Key);
            target.Own.Add(new Truth(truth.Key, target) { Simple = truth.Simple, Claim = truth.Claim });
        }
    }

    private static Layer? FindPromotionTarget(Layer from)
    {
        for (var layer = from; layer is not null; layer = layer.Parent)
        {
            if (layer.Kind is LayerKind.Root
                or LayerKind.Claim
                or LayerKind.If
                or LayerKind.Until
                or LayerKind.Function)
            {
                if (layer.Status == LayerStatus.Open)
                {
                    return layer;
                }
            }
        }
        return null;
    }

    public long? GetPermanent(string name)
    {
        for (var layer = current; layer is not null; layer = layer.Parent)
        {
            if (layer.Permanents.TryGetValue(name, out var value))
            {
                return value;
            }
        }
        return null;
    }

    public bool HasPermanent(string name) => GetPermanent(name) is not null;

    public void SetPermanent(string name, long value)
    {
        for (var layer = current; layer is not null; layer = layer.Parent)
        {
            if (layer.Permanents.ContainsKey(name))
            {
                layer.Permanents[name] = value;
                return;
            }
        }
        current.Permanents[name] = value;
    }
}

public enum LayerKind
{
    Root,
    Claim,
    If,
    Gate,
    Until,
    Function,
    Iteration,
}

public enum LayerStatus
{
    Open,
    Proven,
    Disproven,
    Errored,
}

public sealed class Layer
{
    public Layer(string label, LayerKind kind, Layer parent)
    {
        Label = label;
        Kind = kind;
        Parent = parent;
    }

    public string Label { get; }
    public LayerKind Kind { get; }
    public Layer Parent { get; }
    public LayerStatus Status { get; set; } = LayerStatus.Open;
    public List<Truth> Own { get; } = [];
    public HashSet<string> Removed { get; } = [];
    public HashSet<string> Isolated { get; } = [];
    public List<(string, string)> Fusions { get; } = [];
    public HashSet<string> Premises { get; } = [];
    public Layer? OverrideLayer { get; set; }
    public bool ExpectsError { get; set; }
    public bool SawError { get; set; }
    public Dictionary<string, long> Permanents { get; } = [];
}

public sealed record Truth(string Key, Layer Origin)
{
    public Truth(string key, SimpleClaim simple, Layer origin) : this(key, origin)
    {
        Simple = simple;
    }

    public Truth(string key, Claim claim, Layer origin) : this(key, origin)
    {
        Claim = claim;
    }

    public SimpleClaim? Simple { get; init; }
    public Claim? Claim { get; init; }
}
