using System.Collections.Generic;

namespace Skywatch.Core.Survey
{
    /// <summary>
    /// Engine-agnostic save tree (name, values, child nodes). The KSP layer copies it to and from ConfigNode, so Core
    /// owns the save format and its tests without referencing KSP.
    /// </summary>
    public sealed class DataNode
    {
        public DataNode(string name)
        {
            Name = name;
        }

        public string Name { get; }
        public List<KeyValuePair<string, string>> Values { get; } = new List<KeyValuePair<string, string>>();
        public List<DataNode> Nodes { get; } = new List<DataNode>();

        public DataNode Add(string key, string value)
        {
            Values.Add(new KeyValuePair<string, string>(key, value ?? ""));
            return this;
        }

        public DataNode AddNode(DataNode node)
        {
            if (node != null) Nodes.Add(node);
            return this;
        }

        /// <summary>First value with this key, or null.</summary>
        public string Get(string key)
        {
            foreach (var pair in Values)
            {
                if (pair.Key == key) return pair.Value;
            }
            return null;
        }

        public IEnumerable<DataNode> NodesNamed(string name)
        {
            foreach (var node in Nodes)
            {
                if (node.Name == name) yield return node;
            }
        }
    }
}
