// Port's own component that places a Spline asset in the scene at its transform.
using UnityEngine;

namespace SplineTool
{
	public class SplineWindow : MonoBehaviour
	{
		public Spline spline;

		void Awake()
		{
			if (spline != null) SetWorldPositions();
		}

		public void SetWorldPositions()
		{
			foreach (Waypoint w in spline.waypoints)
			{
				w.position = transform.TransformPoint(w.localPosition);
				w.handles = new Vector3[w.localHandles.Length];
				for (int i = 0; i < w.handles.Length; i++) w.handles[i] = transform.TransformPoint(w.localHandles[i]);
			}
		}
	}
}
