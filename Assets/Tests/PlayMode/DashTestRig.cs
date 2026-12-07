// Created by Peter @sHTiF Stefcek
// Builds a Dash graph in code, runs it on a controller and counts what reaches its outputs.
// Uses only API that exists on Dash main, so the same tests compile against any branch.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Dash.CompatibilityTests
{
    public class DashTestRig
    {
        public const string INPUT = "Input";

        public readonly DashGraph asset;
        public GameObject gameObject { get; private set; }
        public DashController controller { get; private set; }

        private readonly Dictionary<string, int> _outputHits = new Dictionary<string, int>();

        public DashTestRig()
        {
            asset = ScriptableObject.CreateInstance<DashGraph>();
            asset.name = "CompatibilityTestGraph";
        }

        /// <summary>The running copy of the graph (valid after Start).</summary>
        public DashGraph Graph => controller.Graph;

        public Transform Target => controller.transform;

        public T Add<T>(string p_id = null) where T : NodeBase
        {
            T node = (T)NodeBase.Create(typeof(T), asset);
            if (p_id != null) node.GetModel().id = p_id;
            asset.Nodes.Add(node);
            return node;
        }

        public InputNode AddInput(string p_name = INPUT)
        {
            InputNode node = Add<InputNode>();
            node.Model.inputName = p_name;
            return node;
        }

        public OutputNode AddOutput(string p_name)
        {
            OutputNode node = Add<OutputNode>();
            node.Model.outputName = p_name;
            return node;
        }

        public DelayNode AddDelay(float p_time)
        {
            DelayNode node = Add<DelayNode>();
            node.Model.time.SetValue(p_time);
            return node;
        }

        /// <summary>Connects output p_outputIndex of p_from to the input of p_to.</summary>
        public void Link(NodeBase p_from, NodeBase p_to, int p_outputIndex = 0)
        {
            Assert.IsTrue(asset.Connect(p_to, 0, p_from, p_outputIndex),
                "Could not connect " + p_from + " -> " + p_to);
        }

        public void Chain(params NodeBase[] p_nodes)
        {
            for (int i = 0; i < p_nodes.Length - 1; i++)
                Link(p_nodes[i], p_nodes[i + 1]);
        }

        /// <summary>
        /// Creates the controller. The graph cache path is used because it serializes the graph
        /// explicitly, which is the only instancing path that works for a graph built in play mode.
        /// </summary>
        public DashTestRig Start()
        {
            gameObject = new GameObject("DashTestRig");
            controller = gameObject.AddComponent<DashController>();
            controller.useGraphCache = true;
            controller.ChangeGraph(asset);

            Assert.IsNotNull(controller.Graph, "Controller has no graph instance");
            Assert.AreEqual(asset.Nodes.Count, controller.Graph.Nodes.Count, "Graph instance lost nodes");
            Assert.AreEqual(asset.Connections.Count, controller.Graph.Connections.Count,
                "Graph instance lost connections");

            controller.Graph.OnOutput += (node, data) =>
            {
                string name = node.Model.outputName;
                _outputHits[name] = Hits(name) + 1;
            };

            return this;
        }

        public int Hits(string p_outputName)
        {
            return _outputHits.TryGetValue(p_outputName, out int count) ? count : 0;
        }

        public bool Run(bool p_withTarget = true, string p_inputName = INPUT)
        {
            NodeFlowData data = p_withTarget ? NodeFlowDataFactory.Create(Target) : NodeFlowDataFactory.Create();
            return Graph.ExecuteGraphInput(p_inputName, data);
        }

        public Transform Spawned(string p_name = "image")
        {
            return Target.Find(p_name);
        }

        public void Destroy()
        {
            if (gameObject != null) Object.Destroy(gameObject);
            if (asset != null) Object.Destroy(asset);
        }

        public static IEnumerator Wait(float p_seconds)
        {
            float end = Time.time + p_seconds;
            while (Time.time < end)
                yield return null;
        }

        // ---- Version probes ---------------------------------------------------------------
        // Read members that only exist on newer Dash without referencing them at compile time.
        // null means "this Dash version has no such thing".

        /// <summary>True on Dash versions that track each flow as its own execution.</summary>
        public static bool HasExecutions => typeof(DashGraph).GetProperty("LiveExecutionCount") != null;

        /// <summary>
        /// Sets DashRuntimeConfig.errorsCancelFlow and returns its previous value, or null when this
        /// Dash version has no such setting (or no config asset). The config is a shared asset, so
        /// the caller must restore the previous value.
        /// </summary>
        public static bool? SetErrorsCancelFlow(bool p_value)
        {
            FieldInfo field = typeof(DashRuntimeConfig).GetField("errorsCancelFlow");
            DashRuntimeConfig config = DashCore.Instance.Config;

            if (field == null || config == null)
                return null;

            bool previous = (bool)field.GetValue(config);
            field.SetValue(config, p_value);
            return previous;
        }

        public static int? LiveExecutionCount(DashGraph p_graph)
        {
            PropertyInfo property = typeof(DashGraph).GetProperty("LiveExecutionCount",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            return property == null ? (int?)null : (int)property.GetValue(p_graph);
        }

        public static int? ExecutionRegistrySize(DashGraph p_graph)
        {
            FieldInfo field = typeof(DashGraph).GetField("_executions",
                BindingFlags.Instance | BindingFlags.NonPublic);

            if (field == null || field.Name != "_executions" || !typeof(ICollection).IsAssignableFrom(field.FieldType))
                return null;

            // Main has an unrelated, never-populated tween list under a different name; only a
            // list of executions counts.
            if (!field.FieldType.IsGenericType ||
                field.FieldType.GetGenericArguments()[0].Name != "GraphExecution")
                return null;

            ICollection collection = field.GetValue(p_graph) as ICollection;
            return collection == null ? 0 : collection.Count;
        }
    }
}
