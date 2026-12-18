using System.Collections;
using System.Globalization;
using Peritum.Policy.Core.Conditions;
using Peritum.Policy.Core.Model;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Peritum.Policy.Content.Yaml;

public static class YamlSerializers
{
    public static readonly IDeserializer Typed = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .WithAttemptingUnquotedStringTypeDeserialization()
        .WithTypeConverter(new ReadOnlyListConverter())
        .WithTypeConverter(new ConditionNodeConverter())
        .Build();

    public static readonly IDeserializer Objects = new DeserializerBuilder()
        .WithAttemptingUnquotedStringTypeDeserialization()
        .Build();
}

/// <summary>
/// YamlDotNet cannot construct <see cref="IReadOnlyList{T}"/>. Requirement catalogues store sources and role lists as that type.
/// </summary>
public sealed class ReadOnlyListConverter : IYamlTypeConverter
{
    public bool Accepts(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>);

    public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
    {
        var element = type.GetGenericArguments()[0];
        var listType = typeof(List<>).MakeGenericType(element);
        return rootDeserializer(listType);
    }

    public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer) =>
        throw new NotSupportedException("Read-only lists are not written as YAML.");
}

public sealed class ConditionNodeConverter : IYamlTypeConverter
{
    public bool Accepts(Type type) => type == typeof(ConditionNode);

    public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
    {
        if (parser.Current is Scalar scalar && scalar.Value is null or "" or "null" or "Null" or "NULL" or "~")
        {
            parser.MoveNext();
            return null;
        }

        var value = rootDeserializer(typeof(object));
        if (value is null)
            return null;

        try
        {
            return ConditionParser.Parse(value);
        }
        catch (ConditionSyntaxException ex)
        {
            throw new YamlException(ex.Message);
        }
    }

    public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer) =>
        throw new NotSupportedException("Condition nodes are not written as YAML.");
}

public static class YamlNodes
{
    public static Dictionary<string, object?>? AsMap(object? node)
    {
        if (node is not IDictionary untyped)
            return null;

        var map = new Dictionary<string, object?>(untyped.Count, StringComparer.Ordinal);
        foreach (DictionaryEntry entry in untyped)
        {
            var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(key))
                return null;
            map[key] = entry.Value;
        }

        return map;
    }

    public static IList? AsList(object? node) => node as IList;

    public static bool TryWholeNumber(object? node, out long value)
    {
        switch (node)
        {
            case byte or sbyte or short or ushort or int or uint or long:
                value = Convert.ToInt64(node, CultureInfo.InvariantCulture);
                return true;
            case ulong unsigned when unsigned <= long.MaxValue:
                value = (long)unsigned;
                return true;
            case decimal number when number == decimal.Truncate(number) && number >= long.MinValue && number <= long.MaxValue:
                value = (long)number;
                return true;
            case double number when number == Math.Truncate(number) && number >= long.MinValue && number <= long.MaxValue:
                value = (long)number;
                return true;
            case float number when number == Math.Truncate(number) && number >= long.MinValue && number <= long.MaxValue:
                value = (long)number;
                return true;
            default:
                value = 0;
                return false;
        }
    }

    public static bool IsConditionMap(IReadOnlyDictionary<string, object?> map)
    {
        if (map.Count == 0)
            return false;
        var structural = false;
        foreach (var key in map.Keys)
        {
            if (key is "fact" or "all" or "any" or "not")
                structural = true;
            else if (key is not ("eq" or "ne" or "in" or "contains" or "gte" or "lte" or "exists"))
                return false;
        }

        return structural;
    }
}
