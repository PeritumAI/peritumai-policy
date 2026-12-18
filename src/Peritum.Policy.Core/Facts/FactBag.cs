using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Core.Facts;

public sealed class FactBag
{
    private readonly Dictionary<string, FactValue> _values = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Paths => _values.Keys;

    public bool TryGet(string path, out FactValue? value) => _values.TryGetValue(path, out value);

    public void Set(string path, FactValue value) => _values[path] = value;
}
