// Port's own stand-in for the door portal: moves a body that walks through the doorway to the destination. It draws
// nothing, the doorway's renderer is switched off in the scene.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZenFulcrum.Portal
{
	public class Portal : MonoBehaviour
	{
		[Serializable]
		public class PhysicsOptions
		{
			public bool teleportOnTouch;
			public Vector3 teleportOffset;
		}

		public Transform destination;
		public PhysicsOptions physicsOptions;

		// bodies in the doorway, and whether they have been on the front side
		readonly Dictionary<Rigidbody, bool> m_front = new Dictionary<Rigidbody, bool>();

		// A body passes when its origin goes from the front to the back. Its origin, not the middle of its collider: the
		// leaf of the door is a body too, it swings through the doorway while its origin, the hinge, stays in place.
		void OnTriggerStay(Collider other)
		{
			Rigidbody body = other.attachedRigidbody;
			if (body == null || destination == null || !physicsOptions.teleportOnTouch) return;
			Transform t = body.transform;
			bool front = transform.InverseTransformPoint(t.position).z <= 0f, before;
			m_front.TryGetValue(body, out before);
			if (front || !before)
			{
				m_front[body] = front;
				return;
			}
			m_front.Remove(body);
			t.position = destination.TransformPoint(transform.InverseTransformPoint(t.position)) + destination.rotation * physicsOptions.teleportOffset;
			t.rotation = destination.rotation * Quaternion.Inverse(transform.rotation) * t.rotation;
		}

		void OnTriggerExit(Collider other)
		{
			if (other.attachedRigidbody != null) m_front.Remove(other.attachedRigidbody);
		}
	}
}
