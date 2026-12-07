// Created by Peter @sHTiF Stefcek
// Behaviour contract of Dash main, written so that it compiles against any Dash branch.
// Every assertion states what Dash main does today. Run it against main to prove the tests are
// right, then against a candidate branch: each failure is something existing users would notice.

using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Dash.CompatibilityTests
{
    public class DashCompatibilityTests
    {
        private const string DONE = "Done";
        private const string EVENT = "TestEvent";

        private DashTestRig _rig;
        private bool _tolerateErrorLogs;
        private bool? _restoreErrorsCancelFlow;

        [SetUp]
        public void SetUp()
        {
            _rig = new DashTestRig();
            _tolerateErrorLogs = false;
            _restoreErrorsCancelFlow = null;
        }

        // Destroying the controller stops its graph, and that happens at the end of the frame.
        // Wait for it here so anything Dash logs while shutting down is charged to this test and
        // not to whichever test runs next.
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_tolerateErrorLogs)
                LogAssert.ignoreFailingMessages = true;

            _rig.Destroy();
            _rig = null;

            yield return null;

            if (_restoreErrorsCancelFlow != null)
                DashTestRig.SetErrorsCancelFlow(_restoreErrorsCancelFlow.Value);

            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>
        /// For tests that check one specific thing and must not also fail on error logs. The
        /// error logs themselves are covered by LegacyNode_FinishedFlow_ThenStop_LogsNoErrors.
        /// </summary>
        private void TolerateErrorLogs()
        {
            _tolerateErrorLogs = true;
            LogAssert.ignoreFailingMessages = true;
        }

        private SpawnImageNode AddSpawnImage()
        {
            return _rig.Add<SpawnImageNode>();
        }

        /// <summary>A built-in node that raises a Dash error: it spawns, then rejects its settings.</summary>
        private SpawnImageNode AddSpawnImageThatErrors()
        {
            SpawnImageNode node = _rig.Add<SpawnImageNode>();
            node.Model.createSpawnedAttribute = true;
            node.Model.spawnedAttributeName = "";
            return node;
        }

        // =====================================================================================
        // 1. Ordinary flows. Expected to behave the same on every branch.
        // =====================================================================================

        [UnityTest]
        public IEnumerator Flow_WithDelay_ReachesOutputAndGoesIdle()
        {
            _rig.Chain(_rig.AddInput(), _rig.AddDelay(0.2f), _rig.AddOutput(DONE));
            _rig.Start();

            Assert.IsTrue(_rig.Run());
            Assert.AreEqual(0, _rig.Hits(DONE), "Output fired before the delay elapsed");
            Assert.AreEqual(1, _rig.Graph.CurrentExecutionCount, "Delay should be the one running node");

            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(1, _rig.Hits(DONE));
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        [UnityTest]
        public IEnumerator Flow_TwoConcurrentRuns_BothComplete()
        {
            _rig.Chain(_rig.AddInput(), _rig.AddDelay(0.2f), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.05f);
            _rig.Run();

            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(2, _rig.Hits(DONE));
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        [UnityTest]
        public IEnumerator Stop_MidDelay_DownstreamNeverFires()
        {
            _rig.Chain(_rig.AddInput(), _rig.AddDelay(0.3f), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.05f);
            _rig.Graph.Stop();

            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);

            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(0, _rig.Hits(DONE));
        }

        [UnityTest]
        public IEnumerator Stop_ThenRunAgain_Works()
        {
            _rig.Chain(_rig.AddInput(), _rig.AddDelay(0.2f), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.05f);
            _rig.Graph.Stop();
            _rig.Run();

            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(1, _rig.Hits(DONE));
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        [UnityTest]
        public IEnumerator SendEvent_RunsCustomEventNode()
        {
            OnCustomEventNode onEvent = _rig.Add<OnCustomEventNode>();
            onEvent.Model.eventName = EVENT;
            _rig.Chain(onEvent, _rig.AddOutput(DONE));
            _rig.Start();

            _rig.controller.SendEvent(EVENT);
            yield return null;

            Assert.AreEqual(1, _rig.Hits(DONE));
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        [UnityTest]
        public IEnumerator FinishedFlow_ThenStop_KeepsSpawnedObject()
        {
            _rig.Chain(_rig.AddInput(), AddSpawnImage(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;
            Assert.IsNotNull(_rig.Spawned(), "Spawn node did not spawn");

            _rig.Graph.Stop();
            yield return null;

            Assert.IsNotNull(_rig.Spawned(), "A finished flow's spawned object was removed by Stop");
        }

        // =====================================================================================
        // 2. Custom nodes written against main (parameterless OnExecuteEnd, own tween list).
        // =====================================================================================

        [UnityTest]
        public IEnumerator LegacyNode_PassesFlowThroughAndGoesIdle()
        {
            TolerateErrorLogs();

            _rig.Chain(_rig.AddInput(), _rig.Add<LegacyPassNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;

            Assert.AreEqual(1, _rig.Hits(DONE));
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        [UnityTest]
        public IEnumerator LegacyNode_FinishedFlowIsNotCountedAsRunning()
        {
            TolerateErrorLogs();

            _rig.Chain(_rig.AddInput(), _rig.Add<LegacyPassNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;
            Assert.AreEqual(1, _rig.Hits(DONE));

            int? live = DashTestRig.LiveExecutionCount(_rig.Graph);
            if (live == null)
                Assert.Pass("This Dash version does not track executions.");

            Assert.AreEqual(0, live.Value, "A flow that already finished is still reported as running");
        }

        [UnityTest]
        public IEnumerator LegacyNode_RepeatedRunsDoNotAccumulate()
        {
            TolerateErrorLogs();

            _rig.Chain(_rig.AddInput(), _rig.Add<LegacyPassNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            for (int i = 0; i < 50; i++)
                _rig.Run();

            yield return null;
            Assert.AreEqual(50, _rig.Hits(DONE));

            int? size = DashTestRig.ExecutionRegistrySize(_rig.Graph);
            if (size == null)
                Assert.Pass("This Dash version does not track executions.");

            Assert.LessOrEqual(size.Value, 2, "Finished flows pile up in the graph: one object kept per run");
        }

        [UnityTest]
        public IEnumerator LegacyNode_FinishedFlow_ThenStop_KeepsSpawnedObject()
        {
            TolerateErrorLogs();

            _rig.Chain(_rig.AddInput(), AddSpawnImage(), _rig.Add<LegacyPassNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;
            Assert.AreEqual(1, _rig.Hits(DONE));
            Assert.IsNotNull(_rig.Spawned(), "Spawn node did not spawn");

            _rig.Graph.Stop();
            yield return null;

            Assert.IsNotNull(_rig.Spawned(), "A finished flow's spawned object was removed by Stop");
        }

        [UnityTest]
        public IEnumerator LegacyNode_FinishedFlow_ThenStop_LogsNoErrors()
        {
            // No ignoreFailingMessages here: any error or exception logged by Dash fails the test.
            _rig.Chain(_rig.AddInput(), _rig.Add<LegacyPassNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;

            _rig.Graph.Stop();
            yield return null;

            Assert.AreEqual(1, _rig.Hits(DONE));
        }

        [UnityTest]
        public IEnumerator LegacyTweenNode_CompletesAndContinues()
        {
            TolerateErrorLogs();

            _rig.Chain(_rig.AddInput(), _rig.Add<LegacyTweenNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            Assert.AreEqual(0, _rig.Hits(DONE));

            yield return DashTestRig.Wait(0.7f);

            Assert.AreEqual(1, _rig.Hits(DONE));
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        [UnityTest]
        public IEnumerator LegacyTweenNode_FinishedFlowIsNotCountedAsRunning()
        {
            TolerateErrorLogs();

            _rig.Chain(_rig.AddInput(), _rig.Add<LegacyTweenNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.7f);
            Assert.AreEqual(1, _rig.Hits(DONE));

            int? live = DashTestRig.LiveExecutionCount(_rig.Graph);
            if (live == null)
                Assert.Pass("This Dash version does not track executions.");

            Assert.AreEqual(0, live.Value, "A flow that already finished is still reported as running");
        }

        [UnityTest]
        public IEnumerator LegacyTweenNode_StopKillsItsTween()
        {
            TolerateErrorLogs();

            _rig.Chain(_rig.AddInput(), _rig.Add<LegacyTweenNode>(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.05f);
            _rig.Graph.Stop();

            yield return DashTestRig.Wait(0.7f);

            Assert.AreEqual(0, _rig.Hits(DONE));
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        // =====================================================================================
        // 3. Errors raised by a node (SetError / CheckException).
        // =====================================================================================

        [UnityTest]
        public IEnumerator Error_BlocksTheErroringNodesOwnOutput()
        {
            _rig.Chain(_rig.AddInput(), AddSpawnImageThatErrors(), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;

            Assert.AreEqual(0, _rig.Hits(DONE));
        }

        [UnityTest]
        public IEnumerator Error_ParallelBranchStillCompletes()
        {
            InputNode input = _rig.AddInput();
            DelayNode delay = _rig.AddDelay(0.2f);

            // Erroring branch first, healthy branch second: both hang off the same input.
            _rig.Link(input, AddSpawnImageThatErrors());
            _rig.Link(input, delay);
            _rig.Link(delay, _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(1, _rig.Hits(DONE), "An error in one branch stopped an unrelated parallel branch");
        }

        [UnityTest]
        public IEnumerator Error_ParallelBranchAlreadyAnimating_StillCompletes()
        {
            InputNode input = _rig.AddInput();
            DelayNode delay = _rig.AddDelay(0.2f);

            // Healthy branch first, so its tween is already running when the error is raised.
            _rig.Link(input, delay);
            _rig.Link(delay, _rig.AddOutput(DONE));
            _rig.Link(input, AddSpawnImageThatErrors());
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(1, _rig.Hits(DONE), "An error in one branch killed a running tween in another");
        }

        [UnityTest]
        public IEnumerator Error_KeepsObjectSpawnedBeforeTheError()
        {
            _rig.Chain(_rig.AddInput(), AddSpawnImageThatErrors());
            _rig.Start();

            _rig.Run();
            yield return null;
            yield return null;

            Assert.IsNotNull(_rig.Spawned(), "The object spawned before the error was removed");
        }

        [UnityTest]
        public IEnumerator Error_KeepsObjectSpawnedEarlierInTheSameFlow()
        {
            SetActiveNode needsTarget = _rig.Add<SetActiveNode>();
            needsTarget.Model.retarget = true;
            needsTarget.Model.useReference = false;
            needsTarget.Model.isChild = true;
            needsTarget.Model.targetName.SetValue("NoSuchChild");

            _rig.Chain(_rig.AddInput(), AddSpawnImage(), needsTarget, _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;
            yield return null;

            Assert.AreEqual(0, _rig.Hits(DONE), "Retarget to a missing child should have errored");
            Assert.IsNotNull(_rig.Spawned(), "An error later in the flow removed an object spawned earlier");
        }

        [UnityTest]
        public IEnumerator Error_NodeOnLaterRuns_BlockedOnMain_WorksWithExecutions()
        {
            // Accepted difference. Main: once a node errors it never lets a flow through again
            // (a bug). Versions with executions: the next run works.
            SetActiveNode needsChild = _rig.Add<SetActiveNode>();
            needsChild.Model.retarget = true;
            needsChild.Model.useReference = false;
            needsChild.Model.isChild = true;
            needsChild.Model.targetName.SetValue("Kid");

            _rig.Chain(_rig.AddInput(), needsChild, _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;
            Assert.AreEqual(0, _rig.Hits(DONE), "Retarget to a missing child should have errored");

            // The cause of the error is gone for the second run.
            new GameObject("Kid").transform.SetParent(_rig.Target, false);

            _rig.Run();
            yield return null;

            Assert.AreEqual(DashTestRig.HasExecutions ? 1 : 0, _rig.Hits(DONE));
            Assert.AreEqual(0, DashTestRig.HasExecutions ? _rig.Graph.CurrentExecutionCount : 0,
                "The errored run left its node counted as running");
        }

        [UnityTest]
        public IEnumerator Error_ReturningWithoutEnding_DoesNotLeaveFlowRunning()
        {
            TolerateErrorLogs();

            // Retarget nodes report a missing target and return without closing their frame.
            SetActiveNode needsChild = _rig.Add<SetActiveNode>();
            needsChild.Model.retarget = true;
            needsChild.Model.useReference = false;
            needsChild.Model.isChild = true;
            needsChild.Model.targetName.SetValue("NoSuchChild");

            _rig.Chain(_rig.AddInput(), AddSpawnImage(), needsChild, _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return null;

            int? live = DashTestRig.LiveExecutionCount(_rig.Graph);
            if (live == null)
                Assert.Pass("This Dash version does not track executions.");

            Assert.AreEqual(0, live.Value, "An errored flow is still reported as running");
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);

            _rig.Graph.Stop();
            yield return null;

            Assert.IsNotNull(_rig.Spawned(), "Stop removed an object spawned by a flow that had already ended");
        }

        [UnityTest]
        public IEnumerator ErrorsCancelFlow_On_StopsParallelBranchAndRemovesSpawnedObject()
        {
            _restoreErrorsCancelFlow = DashTestRig.SetErrorsCancelFlow(true);
            if (_restoreErrorsCancelFlow == null)
                Assert.Pass("This Dash version has no errorsCancelFlow setting.");

            SetActiveNode needsChild = _rig.Add<SetActiveNode>();
            needsChild.Model.retarget = true;
            needsChild.Model.useReference = false;
            needsChild.Model.isChild = true;
            needsChild.Model.targetName.SetValue("NoSuchChild");

            InputNode input = _rig.AddInput();
            SpawnImageNode spawn = AddSpawnImage();
            DelayNode delay = _rig.AddDelay(0.2f);

            // Healthy branch first so its tween is already running when the other branch errors.
            _rig.Link(input, delay);
            _rig.Link(delay, _rig.AddOutput(DONE));
            _rig.Link(input, spawn);
            _rig.Link(spawn, needsChild);
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(0, _rig.Hits(DONE), "The parallel branch should have been cancelled");
            Assert.IsNull(_rig.Spawned(), "The cancelled flow's spawned object should have been removed");
            Assert.AreEqual(0, _rig.Graph.CurrentExecutionCount);
        }

        // =====================================================================================
        // 4. Stopping a graph while a flow is running.
        //    Accepted difference: main leaves objects spawned by the interrupted flow behind;
        //    versions with executions remove them.
        // =====================================================================================

        [UnityTest]
        public IEnumerator Stop_MidFlow_SpawnedObject_KeptOnMain_RemovedWithExecutions()
        {
            _rig.Chain(_rig.AddInput(), AddSpawnImage(), _rig.AddDelay(0.3f), _rig.AddOutput(DONE));
            _rig.Start();

            _rig.Run();
            yield return DashTestRig.Wait(0.05f);
            Assert.IsNotNull(_rig.Spawned(), "Spawn node did not spawn");

            _rig.Graph.Stop();
            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(0, _rig.Hits(DONE));
            Assert.AreEqual(!DashTestRig.HasExecutions, _rig.Spawned() != null,
                "Spawned object of an interrupted flow: expected kept on main, removed with executions");
        }

        [UnityTest]
        public IEnumerator StopOnDisable_MidFlow_SpawnedObject_KeptOnMain_RemovedWithExecutions()
        {
            _rig.Chain(_rig.AddInput(), AddSpawnImage(), _rig.AddDelay(0.3f), _rig.AddOutput(DONE));
            _rig.Start();
            _rig.controller.stopOnDisable = true;

            _rig.Run();
            yield return DashTestRig.Wait(0.05f);
            Assert.IsNotNull(_rig.Spawned(), "Spawn node did not spawn");

            _rig.controller.enabled = false;
            yield return DashTestRig.Wait(0.6f);

            Assert.AreEqual(0, _rig.Hits(DONE));
            Assert.AreEqual(!DashTestRig.HasExecutions, _rig.Spawned() != null,
                "Spawned object of an interrupted flow: expected kept on main, removed with executions");
        }

        // =====================================================================================
        // 5. Public API shape that user code and scenes bind to.
        // =====================================================================================

        [Test]
        public void Api_SendEvent_ReturnsVoid()
        {
            foreach (Type type in new[] { typeof(DashController), typeof(DashGraph) })
            {
                MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public)
                    .Where(m => m.Name == "SendEvent").ToArray();

                Assert.IsNotEmpty(methods, type.Name + " has no SendEvent");

                foreach (MethodInfo method in methods)
                {
                    Assert.AreEqual(typeof(void), method.ReturnType,
                        type.Name + "." + method + " no longer returns void; code that passes it as an Action stops compiling");
                }
            }
        }

        [UnityTest]
        public IEnumerator Api_SendEvent_BindsToStringAction()
        {
            _rig.Chain(_rig.AddInput(), _rig.AddOutput(DONE));
            _rig.Start();
            yield return null;

            // What `Action<string> a = controller.SendEvent;` compiles to.
            MethodInfo method = typeof(DashController).GetMethod("SendEvent", new[] { typeof(string) });
            Assert.IsNotNull(method);

            Delegate bound = Delegate.CreateDelegate(typeof(Action<string>), _rig.controller, method, false);

            Assert.IsNotNull(bound, "DashController.SendEvent(string) can no longer be used as an Action<string>");
        }

        [UnityTest]
        public IEnumerator Api_InspectorWiredSendEvent_StillFires()
        {
#if UNITY_EDITOR
            OnCustomEventNode onEvent = _rig.Add<OnCustomEventNode>();
            onEvent.Model.eventName = EVENT;
            _rig.Chain(onEvent, _rig.AddOutput(DONE));
            _rig.Start();

            // Same data a Button stores when SendEvent(string) is picked in the inspector.
            UnityEventHolder holder = _rig.gameObject.AddComponent<UnityEventHolder>();
            SerializedObject serialized = new SerializedObject(holder);
            SerializedProperty calls = serialized.FindProperty("onFire.m_PersistentCalls.m_Calls");
            Assert.IsNotNull(calls, "UnityEvent layout changed; update this test");

            calls.arraySize = 1;
            SerializedProperty call = calls.GetArrayElementAtIndex(0);
            call.FindPropertyRelative("m_Target").objectReferenceValue = _rig.controller;
            call.FindPropertyRelative("m_TargetAssemblyTypeName").stringValue =
                typeof(DashController).FullName + ", " + typeof(DashController).Assembly.GetName().Name;
            call.FindPropertyRelative("m_MethodName").stringValue = "SendEvent";
            call.FindPropertyRelative("m_Mode").intValue = 5; // PersistentListenerMode.String
            call.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = EVENT;
            call.FindPropertyRelative("m_CallState").intValue = 2; // RuntimeOnly
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreEqual(1, holder.onFire.GetPersistentEventCount());

            holder.onFire.Invoke();
            yield return null;

            Assert.AreEqual(1, _rig.Hits(DONE), "A UnityEvent wired to DashController.SendEvent did not reach the graph");
#else
            yield return null;
            Assert.Ignore("Editor only.");
#endif
        }

        [Test]
        public void Api_ReservedParameterNames_AreAllStillThere()
        {
            string[] expected = { "TARGET", "EVENT", "STOP_MODE" };
            foreach (string name in expected)
            {
                Assert.IsNotNull(
                    typeof(DashReservedParameterNames).GetField(name, BindingFlags.Static | BindingFlags.Public),
                    "DashReservedParameterNames." + name + " was removed; code that uses it stops compiling");
            }
        }

        [Test]
        public void Api_StopMode_KeepsItsSavedValues()
        {
            // Saved graphs store this enum by number.
            Assert.AreEqual(0, (int)StopMode.NONE);
            Assert.AreEqual(1, (int)StopMode.GRAPH);
            Assert.AreEqual(2, (int)StopMode.CONNECTED);
        }

        // =====================================================================================
        // 6. Graph assets saved with main still load.
        // =====================================================================================

        [Test]
        public void SavedGraphAssets_LoadCompletely()
        {
#if UNITY_EDITOR
            string[] guids = AssetDatabase.FindAssets("t:DashGraph", new[] { "Assets" });
            int checkedCount = 0;

            foreach (string path in guids.Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                if (path.StartsWith("Assets/Plugins/"))
                    continue;

                DashGraph graph = AssetDatabase.LoadAssetAtPath<DashGraph>(path);
                Assert.IsNotNull(graph, "Could not load " + path);

                Assert.IsFalse(graph.Nodes.Any(n => n == null), path + " has null nodes");
                Assert.IsFalse(graph.Nodes.Any(n => !n.HasModel()), path + " has nodes without a model");
                Assert.IsFalse(graph.Connections.Any(c => c == null), path + " has null connections");

                // Some saved graphs already carry connections to ports that no longer exist; that
                // is a property of the asset, so it is reported for comparison, not asserted.
                int invalid = graph.Connections.Count(c => !c.IsValid());

                DashGraph instance = DashGraphCache.GetInstance(graph);
                Assert.AreEqual(graph.Nodes.Count, instance.Nodes.Count, path + " lost nodes when instanced");
                Assert.AreEqual(graph.Connections.Count, instance.Connections.Count,
                    path + " lost connections when instanced");
                UnityEngine.Object.Destroy(instance);

                string types = string.Join(",", graph.Nodes.GroupBy(n => n.GetType().Name).OrderBy(g => g.Key)
                    .Select(g => g.Key + "x" + g.Count()));
                string stopModes = string.Join(",", graph.GetNodesByType<StopNode>()
                    .Select(n => n.Id + "=" + n.Model.stopMode.GetValue(null)));

                // One line per asset so two runs on different Dash versions can be compared.
                Debug.Log("DASHGRAPH|" + path + "|nodes=" + graph.Nodes.Count + "|connections=" +
                          graph.Connections.Count + "|invalid=" + invalid + "|stop=" + stopModes + "|" + types);

                checkedCount++;
            }

            Assert.Greater(checkedCount, 0, "No graph assets found to check");
#else
            Assert.Ignore("Editor only.");
#endif
        }
    }
}
