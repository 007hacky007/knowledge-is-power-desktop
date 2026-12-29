// Shared state machine for the PS4 system dialogs on desktop: nothing is drawn. A dialog the player would answer
// finishes on the next status poll as "cancelled"; wait/progress dialogs stay open until the game closes them.
namespace Wish.Core
{
	internal sealed class PortCommonDialogState
	{
		public const int StatusNone = 0;
		public const int StatusInitialized = 1;
		public const int StatusRunning = 2;
		public const int StatusFinished = 3;
		public const int ErrorInvalidState = unchecked((int)0x80B80003);

		private readonly string m_name;
		private int m_status = StatusNone;
		private bool m_hold;
		private bool m_closedByApp;

		public PortCommonDialogState(string name) { m_name = name; }
		public int Status { get { return m_status; } }
		public bool IsFinished { get { return m_status == StatusFinished; } }
		public bool ClosedByApp { get { return m_closedByApp; } }

		public int Initialize() { m_status = StatusInitialized; m_hold = false; m_closedByApp = false; return 0; }
		public int Terminate() { m_status = StatusNone; m_hold = false; m_closedByApp = false; return 0; }
		public int Open(string what) { return Open(what, false); }
		public int Open(string what, bool hold)
		{
			m_status = StatusRunning;
			m_hold = hold;
			m_closedByApp = false;
			if (!string.IsNullOrEmpty(what))
			{
				UnityEngine.Debug.Log("[" + m_name + " stub] not shown on this platform, " + (hold ? "held open until closed by the game: " : "reported as cancelled: ") + what);
			}
			return 0;
		}
		public int Close()
		{
			if (m_status == StatusRunning) { m_status = StatusFinished; m_closedByApp = true; }
			return 0;
		}
		public int Update()
		{
			if (m_status == StatusRunning && !m_hold) { m_status = StatusFinished; }
			return m_status;
		}
	}
}
