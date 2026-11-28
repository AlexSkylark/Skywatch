using Skywatch.Core.Survey;

namespace Skywatch.Observatory
{
    /// <summary>Copies Core's save tree (DataNode) to and from KSP's ConfigNode. Translation only.</summary>
    internal static class DataNodeConverter
    {
        public static void WriteInto(ConfigNode target, DataNode source)
        {
            foreach (var pair in source.Values)
                target.AddValue(pair.Key, pair.Value);
            foreach (var child in source.Nodes)
                WriteInto(target.AddNode(child.Name), child);
        }

        public static DataNode Read(ConfigNode source)
        {
            if (source == null) return null;
            var node = new DataNode(source.name);
            foreach (ConfigNode.Value value in source.values)
                node.Add(value.name, value.value);
            foreach (ConfigNode child in source.nodes)
                node.AddNode(Read(child));
            return node;
        }
    }
}
