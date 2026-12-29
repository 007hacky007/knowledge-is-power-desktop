// Port's own stand-in for the PS4 input module: Unity's standalone module, which reads the same serialized names
// (axes and buttons), fed by the port's keyboard layer instead of UnityEngine.Input.
using UnityEngine;
using UnityEngine.EventSystems;

namespace InputModules
{
    public class PS4InputModule : StandaloneInputModule
    {
        [SerializeField] float m_RepeatSpeed = 4f;

        protected override void Awake()
        {
            base.Awake();
            inputActionsPerSecond = m_RepeatSpeed;
            inputOverride = gameObject.AddComponent<PadInput>();
        }

        // Unity's module does nothing while the window is in the background, and then starts without a selection.
        // There is no mouse here, so the menu only needs the steps below and they are safe at any time.
        public override void ActivateModule()
        {
            base.ActivateModule();
            if (eventSystem.currentSelectedGameObject == null)
                eventSystem.SetSelectedGameObject(eventSystem.firstSelectedGameObject, GetBaseEventData());
        }

        public override void Process()
        {
            bool used = SendUpdateEventToSelectedObject();
            if (!eventSystem.sendNavigationEvents) return;
            if (!used) used = SendMoveEventToSelectedObject();
            if (!used) SendSubmitEventToSelectedObject();
        }
    }
}
