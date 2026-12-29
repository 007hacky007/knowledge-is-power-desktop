// The port's own code: what Unity's input module sees. Buttons and axes come from the port's keyboard layer (which also
// takes scripted keys); there is no mouse, because a click beside a button would drop the menu selection.
using UnityEngine;
using UnityEngine.EventSystems;

namespace InputModules
{
    public class PadInput : BaseInput
    {
        public override bool mousePresent { get { return false; } }
        public override int touchCount { get { return 0; } }
        public override bool GetMouseButtonDown(int button) { return false; }
        public override bool GetMouseButtonUp(int button) { return false; }
        public override bool GetMouseButton(int button) { return false; }
        public override float GetAxisRaw(string axisName) { return global::Input.GetAxisRaw(axisName); }
        public override bool GetButtonDown(string buttonName) { return global::Input.GetButtonDown(buttonName); }
    }
}
