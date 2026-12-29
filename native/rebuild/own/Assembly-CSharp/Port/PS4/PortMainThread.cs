// Runs a delegate on the Unity main thread and waits for it (Texture2D.LoadImage / EncodeToJPG are main-thread only,
// the game calls the JPEG codec from a worker thread). Callers on the main thread run inline.
// The game's worker threads do not catch exceptions, so a failure or a timeout returns default(T) instead of throwing:
// an exception here would end the thread and with it every later portrait.
namespace Wish.Core
{
	internal static class PortMainThread
	{
		internal static int TimeoutMs = 15000;
		private static int s_mainId = -1;
		private static readonly global::System.Collections.Generic.Queue<global::System.Action> s_queue = new global::System.Collections.Generic.Queue<global::System.Action>();

		[global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Init()
		{
			s_mainId = global::System.Threading.Thread.CurrentThread.ManagedThreadId;
			global::UnityEngine.GameObject go = new global::UnityEngine.GameObject("PortMainThread");
			go.hideFlags = global::UnityEngine.HideFlags.HideAndDontSave;
			global::UnityEngine.Object.DontDestroyOnLoad(go);
			go.AddComponent<PortMainThreadPump>();
		}

		internal static void Drain()
		{
			while (true)
			{
				global::System.Action a;
				lock (s_queue)
				{
					if (s_queue.Count == 0) { return; }
					a = s_queue.Dequeue();
				}
				a();
			}
		}

		public static T Run<T>(global::System.Func<T> f)
		{
			if (s_mainId < 0 || global::System.Threading.Thread.CurrentThread.ManagedThreadId == s_mainId)
			{
				return f();
			}
			T result = default(T);
			int state = 0; // 0 waiting, 1 started, 2 given up
			global::System.Threading.ManualResetEvent done = new global::System.Threading.ManualResetEvent(false);
			lock (s_queue)
			{
				s_queue.Enqueue(delegate
				{
					if (global::System.Threading.Interlocked.CompareExchange(ref state, 1, 0) != 0) { return; }
					try { result = f(); }
					catch (global::System.Exception e) { global::UnityEngine.Debug.LogException(e); }
					finally { done.Set(); }
				});
			}
			if (!done.WaitOne(TimeoutMs))
			{
				if (global::System.Threading.Interlocked.CompareExchange(ref state, 2, 0) == 0)
				{
					global::UnityEngine.Debug.LogWarning("[PortMainThread] main thread did not service the request in time");
					return default(T);
				}
				done.WaitOne(); // it started just before the timeout: let it finish
			}
			return result;
		}
	}

	internal class PortMainThreadPump : global::UnityEngine.MonoBehaviour
	{
		private void Update() { PortMainThread.Drain(); }
	}
}
