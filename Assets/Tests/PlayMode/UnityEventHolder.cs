// Created by Peter @sHTiF Stefcek
// Stands in for a Button or any component whose UnityEvent is wired in the inspector.

using UnityEngine;
using UnityEngine.Events;

namespace Dash.CompatibilityTests
{
    public class UnityEventHolder : MonoBehaviour
    {
        public UnityEvent onFire = new UnityEvent();
    }
}
