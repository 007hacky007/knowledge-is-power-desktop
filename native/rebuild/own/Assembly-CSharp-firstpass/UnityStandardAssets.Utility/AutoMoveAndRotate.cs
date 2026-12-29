// Port's own spinner for the challenge tokens.
using System;
using UnityEngine;

namespace UnityStandardAssets.Utility
{
	public class AutoMoveAndRotate : MonoBehaviour
	{
		[Serializable]
		public class Vector3andSpace
		{
			public Vector3 value;
			public Space space;
		}

		public Vector3andSpace rotateDegreesPerSecond;

		void Update()
		{
			transform.Rotate(rotateDegreesPerSecond.value * Time.deltaTime, rotateDegreesPerSecond.space);
		}
	}
}
