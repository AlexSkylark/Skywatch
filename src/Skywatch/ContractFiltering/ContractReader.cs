using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Contracts;
using FinePrint.Utilities;
using Skywatch.Core.Filtering;
using PartTestParameter = Contracts.Parameters.PartTest;

namespace Skywatch.ContractFiltering
{
    /// <summary>
    /// Turns a stock contract into the facts Core judges: the bodies it holds and its visible texts. Reads only; no
    /// rule here.
    ///
    /// Bodies come from the FIELDS of the contract and of every parameter (CelestialBody, collections of them, progress
    /// milestones), never from properties: getters of third-party types may do work or throw. Contract packs that keep a
    /// CelestialBody in their own types are covered without knowing them.
    /// </summary>
    internal static class ContractReader
    {
        private static readonly Dictionary<Type, FieldInfo[]> BodyFields = new Dictionary<Type, FieldInfo[]>();
        private static readonly Regex Markup = new Regex("<[^<>]*>", RegexOptions.Compiled);

        public static ContractFacts Read(Contract contract, ContractStage stage)
        {
            var bodies = new List<string>();
            var texts = new List<string>();

            AddFields(bodies, contract, typeof(Contract));
            Add(texts, contract.Title);
            Add(texts, contract.Synopsys);
            Add(texts, Description(contract));
            Add(texts, contract.Notes);

            foreach (var parameter in contract.AllParameters)
            {
                if (parameter == null) continue;
                AddFields(bodies, parameter, typeof(ContractParameter));
                // The part test parameter keeps its body as a name.
                if (parameter is PartTestParameter partTest && !string.IsNullOrEmpty(partTest.body))
                    bodies.Add(partTest.body);
                Add(texts, parameter.Title);
                Add(texts, parameter.Notes);
            }

            return new ContractFacts(stage, bodies, texts);
        }

        /// <summary>The description builds a random story and reseeds Unity's global generator: restore it.</summary>
        private static string Description(Contract contract)
        {
            var state = UnityEngine.Random.state;
            try
            {
                return contract.Description;
            }
            finally
            {
                UnityEngine.Random.state = state;
            }
        }

        private static void Add(List<string> texts, string text)
        {
            if (!string.IsNullOrEmpty(text)) texts.Add(Markup.Replace(text, " "));
        }

        private static void AddFields(List<string> bodies, object owner, Type stopAt)
        {
            foreach (var field in FieldsOf(owner.GetType(), stopAt))
            {
                var value = field.GetValue(owner);
                if (value is CelestialBody body) AddBody(bodies, body);
                else if (value is ProgressMilestone milestone) AddBody(bodies, milestone.body);
                else if (value is IEnumerable<CelestialBody> many)
                {
                    foreach (var one in many) AddBody(bodies, one);
                }
            }
        }

        private static void AddBody(List<string> bodies, CelestialBody body)
        {
            if (body != null) bodies.Add(body.bodyName);
        }

        private static FieldInfo[] FieldsOf(Type type, Type stopAt)
        {
            if (BodyFields.TryGetValue(type, out var cached)) return cached;

            var fields = new List<FieldInfo>();
            for (var current = type; current != null && current != stopAt; current = current.BaseType)
            {
                foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                        BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var kind = field.FieldType;
                    if ((kind == typeof(CelestialBody) || kind == typeof(ProgressMilestone) ||
                         typeof(IEnumerable<CelestialBody>).IsAssignableFrom(kind)) && !IsIgnored(field))
                        fields.Add(field);
                }
            }
            cached = fields.ToArray();
            BodyFields[type] = cached;
            return cached;
        }

        /// <summary>
        /// The Sentinel contract's inner body only bounds the orbit it asks for and is usually not mentioned anywhere,
        /// so it must not remove the offer. If the text does name it, the name scan finds it.
        /// </summary>
        private static bool IsIgnored(FieldInfo field) =>
            field.DeclaringType == typeof(SentinelMission.SentinelContract) && field.Name == "innerBody";
    }
}
