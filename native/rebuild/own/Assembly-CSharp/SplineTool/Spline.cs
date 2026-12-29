// Port's own type for the throw paths: a chain of cubic Bezier segments, evaluated at constant speed.
using UnityEngine;

namespace SplineTool
{
	public class Spline : ScriptableObject
	{
		public Waypoint[] waypoints;

		const int Samples = 32;

		// Point at fraction t of the path that starts at point 0 and follows the first way on.
		public Vector3 SimpleEvaluate(float t)
		{
			float total = 0f;
			for (int i = 0; waypoints[i].subways.Length > 0; i = waypoints[i].subways[0])
				total += Walk(i, float.MaxValue, out _);
			float left = Mathf.Clamp01(t) * total;
			Vector3 end = waypoints[0].position;
			for (int i = 0; waypoints[i].subways.Length > 0; i = waypoints[i].subways[0])
			{
				float length = Walk(i, left, out end);
				if (left <= length) break;
				left -= length;
			}
			return end;
		}

		// Walks up to 'distance' along the segment that leaves point i; returns the length walked.
		float Walk(int i, float distance, out Vector3 at)
		{
			Waypoint a = waypoints[i];
			int j = a.subways[0];
			Waypoint b = waypoints[j];
			Vector3 p1 = a.handles[0];
			Vector3 p2 = b.handles[b.subways.Length + System.Array.IndexOf(b.reversedWays, i)];
			at = a.position;
			float length = 0f;
			for (int s = 1; s <= Samples; s++)
			{
				float u = s / (float)Samples, v = 1f - u;
				Vector3 next = v * v * v * a.position + 3f * v * v * u * p1 + 3f * v * u * u * p2 + u * u * u * b.position;
				float step = Vector3.Distance(at, next);
				if (length + step >= distance)
				{
					at = Vector3.Lerp(at, next, step > 0f ? (distance - length) / step : 0f);
					return distance;
				}
				length += step;
				at = next;
			}
			return length;
		}
	}
}
