// Port's own connects a component to the triggers listed (by id) in its serialized triggerList.
using System;
using System.Collections.Generic;
using PortAudio;
using UnityEngine;

public abstract class AkUnityEventHandler : MonoBehaviour
{
    public const int START_TRIGGER_ID = 1281810935;     // fires from Start; not a component

    public List<int> triggerList = new List<int> { START_TRIGGER_ID };
    public bool useOtherObject;

    // The scenes' trigger ids are the hashed names of the trigger types; these are the ones they use.
    static readonly Type[] s_types =
    {
        typeof(AnimationAudioTrigger), typeof(AkTriggerEnable), typeof(AkTriggerDisable),
        typeof(AkTriggerCollisionEnter), typeof(AkTriggerCollisionExit), typeof(AkTriggerEnter),
    };

    public abstract void HandleEvent(GameObject in_gameObject);

    protected virtual void Awake()
    {
        foreach (int id in triggerList)
        {
            if (id == START_TRIGGER_ID)
                continue;
            Type type = TypeOf(id);
            if (type == null)
            {
                Debug.LogWarning("unknown audio trigger " + id + " on " + name);
                continue;
            }
            // AddComponent runs OnEnable at once, so a new enable trigger does not fire for this activation.
            AkTriggerBase trigger = (AkTriggerBase)GetComponent(type);
            if (trigger == null)
                trigger = (AkTriggerBase)gameObject.AddComponent(type);
            trigger.triggerDelegate += HandleEvent;
        }
    }

    protected virtual void Start()
    {
        if (triggerList.Contains(START_TRIGGER_ID))
            HandleEvent(null);
    }

    protected virtual void OnDestroy()
    {
        foreach (AkTriggerBase trigger in GetComponents<AkTriggerBase>())
            trigger.triggerDelegate -= HandleEvent;
    }

    static Type TypeOf(int id)
    {
        foreach (Type type in s_types)
            if (unchecked((int)PaIds.Hash(type.Name)) == id)
                return type;
        return null;
    }
}
