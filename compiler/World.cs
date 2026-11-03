namespace WorldExecuteMe.Compiler;

//! the world model: persistent layers with structural truths.
//! each scope owns a parent pointer plus a diff of its own truths.
//! lookup walks up; promotion writes into the nearest unproven ancestor.
public sealed class World
{
    private readonly List<Layer> allLayers = [];
    private readonly List<Layer> hypothesisStack = [];
    private Layer root;
    private Layer current;

    public World()
    {
        root = CreateLayer("root", LayerKind.Root, null);
        current = root;
    }

    private Layer CreateLayer(string label, LayerKind kind, Layer? parent)
    {
        var layer = new Layer(label, kind, parent ?? current);
        allLayers.Add(layer);
        return layer;
    }

    public void EnterClaim(string label) => EnterHypothesis(label, LayerKind.Claim);
    public void EnterIf(string label) => EnterHypothesis(label, LayerKind.If);
    public void EnterUntil(string label) => EnterHypothesis(label, LayerKind.Until);
    public void EnterFunction(string label) => EnterHypothesis(label, LayerKind.Function);
    public void EnterCarry(string label) => EnterHypothesis(label, LayerKind.Carry);

    private void EnterHypothesis(string label, LayerKind kind)
    {
        var layer = CreateLayer(label, kind, current);
        hypothesisStack.Add(current);
        current = layer;
    }

    public Layer ExitCurrent()
    {
        var exited = current;
        current = hypothesisStack.Count > 0 ? hypothesisStack[^1] : root;
        if (hypothesisStack.Count > 0)
        {
            hypothesisStack.RemoveAt(hypothesisStack.Count - 1);
        }
        return exited;
    }

    public Layer Current => current;
    public Layer Root => root;
    public IReadOnlyList<Layer> AllLayers => allLayers;

    public bool IsProven(string key) => FindTruth(key) is not null;
    public bool TryGetValue(string key, out Truth? truth) => (truth = FindTruth(key)) is not null;

    public Truth? FindTruth(string key)
    {
        var layer = current;
        while (layer is not null)
        {
            if (layer.Status == LayerStatus.Disproven || layer.Status == LayerStatus.Errored)
            {
                layer = layer.Parent;
                continue;
            }

            var found = layer.Own.FirstOrDefault(t => t.Key == key);
            if (found is not null)
            {
                return found;
            }
            layer = layer.Parent;
        }
        return null;
    }

    public Truth? FindLocalTruth(string key)
    {
        return current.Own.FirstOrDefault(t => t.Key == key);
    }

    public void AddTruth(Truth truth)
    {
        if (current.Own.Any(t => t.Key == truth.Key))
        {
            return;
        }

        var counterpart = ClaimKey.NegateKey(truth.Key);
        if (FindTruth(counterpart) is not null)
        {
            current.Status = LayerStatus.Disproven;
            return;
        }

        current.Own.Add(truth);
    }

    public void RemoveTruth(string key)
    {
        current.Own.RemoveAll(t => t.Key == key);
    }

    public void MarkIsolated(string entity)
    {
        current.Isolated.Add(entity);
    }

    public bool IsIsolated(string entity)
    {
        var layer = current;
        while (layer is not null)
        {
            if (layer.Isolated.Contains(entity))
            {
                return true;
            }
            layer = layer.Parent;
        }
        return false;
    }

    public void Fuse(string a, string b)
    {
        current.Fusions.Add((a, b));
    }

    public bool AreFused(string a, string b)
    {
        var layer = current;
        while (layer is not null)
        {
            if (layer.Fusions.Any(f => (f.Item1 == a && f.Item2 == b) || (f.Item1 == b && f.Item2 == a)))
            {
                return true;
            }
            layer = layer.Parent;
        }
        return false;
    }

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
            if (from.Kind == LayerKind.If && truth.Key == from.Premise)
            {
                continue;
            }

            if (target.Own.Any(t => t.Key == truth.Key))
            {
                continue;
            }

            var counterpart = ClaimKey.NegateKey(truth.Key);
            if (target.Own.Any(t => t.Key == counterpart))
            {
                target.Status = LayerStatus.Disproven;
                return;
            }

            target.Own.Add(truth with { Origin = target });
        }
    }

    private Layer? FindPromotionTarget(Layer from)
    {
        var layer = from;
        while (layer is not null)
        {
            if (layer.Kind is LayerKind.Claim or LayerKind.If or LayerKind.Until or LayerKind.Function)
            {
                if (layer.Status == LayerStatus.Open)
                {
                    return layer;
                }
            }
            layer = layer.Parent;
        }
        return null;
    }

    public long? GetPermanent(string name)
    {
        var layer = current;
        while (layer is not null)
        {
            if (layer.Permanents.TryGetValue(name, out var value))
            {
                return value;
            }
            layer = layer.Parent;
        }
        return null;
    }

    public void SetPermanent(string name, long value)
    {
        var layer = current;
        while (layer is not null)
        {
            if (layer.Permanents.ContainsKey(name))
            {
                layer.Permanents[name] = value;
                return;
            }
            layer = layer.Parent;
        }
        current.Permanents[name] = value;
    }

    public bool HasPermanentLocal(string name)
    {
        return current.Permanents.ContainsKey(name);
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
    Carry,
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
    public HashSet<string> Isolated { get; } = [];
    public List<(string, string)> Fusions { get; } = [];
    public bool ExpectsError { get; set; }
    public bool SawError { get; set; }
    public string? Premise { get; set; }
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