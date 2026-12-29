// Port's own type for one point of the power play throw paths, holding the values of the Spline assets.
using System;
using UnityEngine;

namespace SplineTool
{
	[Serializable]
	public class Waypoint
	{
		public Vector3 localPosition;
		public int[] subways;      // indices of the following points
		public int[] reversedWays; // indices of the preceding points
		public Vector3[] localHandles; // one per entry of subways, then one per entry of reversedWays
		[NonSerialized] public Vector3 position;
		[NonSerialized] public Vector3[] handles;
	}
}
