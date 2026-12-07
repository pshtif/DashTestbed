// Created by Peter @sHTiF Stefcek
// Custom nodes written the way projects on Dash main write them today: the parameterless
// OnExecuteEnd() and a private tween list. They must keep compiling and behaving on any Dash
// version that is released as a drop-in update.

using System;
using System.Collections.Generic;
using Dash.Attributes;

// The parameterless OnExecuteEnd() is the only overload on main; newer Dash marks it obsolete.
#pragma warning disable 0618
// A custom node owning its own _activeTweens hides the base field on newer Dash.
#pragma warning disable 0108

namespace Dash.CompatibilityTests
{
    public class LegacyPassNodeModel : NodeModelBase { }

    /// <summary>Synchronous custom node: ends its frame the old way and continues.</summary>
    [Category(NodeCategoryType.OTHER, "Tests")]
    [InputCount(1)]
    [OutputCount(1)]
    public class LegacyPassNode : NodeBase<LegacyPassNodeModel>
    {
        protected override void OnExecuteStart(NodeFlowData p_flowData)
        {
            OnExecuteEnd();
            OnExecuteOutput(0, p_flowData);
        }
    }

    public class LegacyTweenNodeModel : NodeModelBase
    {
        public float time = 0.3f;
    }

    /// <summary>Asynchronous custom node copied from the shape of main's DelayNode.</summary>
    [Category(NodeCategoryType.OTHER, "Tests")]
    [InputCount(1)]
    [OutputCount(1)]
    public class LegacyTweenNode : NodeBase<LegacyTweenNodeModel>
    {
        [NonSerialized]
        protected List<DashTween> _activeTweens;

        protected override void OnExecuteStart(NodeFlowData p_flowData)
        {
            if (_activeTweens == null) _activeTweens = new List<DashTween>();

            DashTween tween = DashTween.To(Graph.Controller, 0, 1, Model.time);

            tween.OnComplete(() =>
            {
                OnExecuteEnd();
                OnExecuteOutput(0, p_flowData);
                _activeTweens.Remove(tween);
            });

            _activeTweens.Add(tween);
            tween.Start();
        }

        public override bool IsSynchronous()
        {
            return false;
        }

        protected override void Stop_Internal()
        {
            _activeTweens?.ForEach(t => t.Kill(false));
            _activeTweens = new List<DashTween>();
        }
    }
}
