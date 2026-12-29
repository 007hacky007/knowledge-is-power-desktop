// PS4 native layer replaced by a managed no-op stand-in (desktop port).
namespace UnityEngine.PS4
{
	public sealed class PS4Input : object
	{
		public static global::UnityEngine.PS4.PS4Input.UserServiceEventDelegate OnUserServiceEvent;
		private PS4Input() { }
		public static void TriggerOnUserServiceEvent(uint eventtype, uint userid) { }
		public static global::UnityEngine.Vector3 GetLastAcceleration(int id) { return default; }
		private static void INTERNAL_CALL_GetLastAcceleration(int id, out global::UnityEngine.Vector3 value) { value = default; }
		public static global::UnityEngine.Vector3 GetLastGyro(int id) { return default; }
		private static void INTERNAL_CALL_GetLastGyro(int id, out global::UnityEngine.Vector3 value) { value = default; }
		public static global::UnityEngine.Vector4 GetLastOrientation(int id) { return default; }
		private static void INTERNAL_CALL_GetLastOrientation(int id, out global::UnityEngine.Vector4 value) { value = default; }
		public static void GetLastTouchData(int id, out int touchNum, out int touch0x, out int touch0y, out int touch0id, out int touch1x, out int touch1y, out int touch1id) { touchNum = default; touch0x = default; touch0y = default; touch0id = default; touch1x = default; touch1y = default; touch1id = default; }
		public static void GetPadControllerInformation(int id, out float touchpixelDensity, out int touchResolutionX, out int touchResolutionY, out int analogDeadZoneLeft, out int analogDeadZoneright, out global::UnityEngine.PS4.PS4Input.ConnectionType connectionType) { touchpixelDensity = default; touchResolutionX = default; touchResolutionY = default; analogDeadZoneLeft = default; analogDeadZoneright = default; connectionType = default; }
		public static void GetPadControllerInformation_INTERNAL(int id, out float touchpixelDensity, out int touchResolutionX, out int touchResolutionY, out int analogDeadZoneLeft, out int analogDeadZoneright, out int connectionType) { touchpixelDensity = default; touchResolutionX = default; touchResolutionY = default; analogDeadZoneLeft = default; analogDeadZoneright = default; connectionType = default; }
		public static void PadSetMotionSensorState(int id, bool bEnable) { }
		public static void PadSetTiltCorrectionState(int id, bool bEnable) { }
		public static void PadSetAngularVelocityDeadbandState(int id, bool bEnable) { }
		public static void PadSetLightBar(int id, int red, int green, int blue) { }
		public static void PadResetLightBar(int id) { }
		public static void PadSetVibration(int id, int largeMotor, int smallMotor) { }
		public static void PadResetOrientation(int id) { }
		public static bool PadIsConnected(int id) { return default; }
		public static bool AimIsConnected(int id) { return default; }
		public static int PadGetDeviceTypeForHandle(int handle) { return default; }
		public static int PadGetUsersPadHandles(int maxNumberControllers, int[] handles) { return default; }
		public static int PadGetUsersPadHandles(int maxNumberControllers) { return default; }
		public static int PadGetUsersPadHandles2(int maxNumberControllers, int[] handles) { return default; }
		public static int PadGetUsersPadHandles2(int maxNumberControllers) { return default; }
		private static void Internal_PadGetUsersDetails(int slot, out global::UnityEngine.PS4.PS4Input.LoggedInUser details) { details = default; }
		private static void Internal_PadRefreshUsersDetails(int slot, out global::UnityEngine.PS4.PS4Input.LoggedInUser details) { details = default; }
		public static global::UnityEngine.PS4.PS4Input.LoggedInUser PadGetUsersDetails(int slot) { return default; }
		public static global::UnityEngine.PS4.PS4Input.LoggedInUser PadRefreshUsersDetails(int slot) { return default; }
		public static global::UnityEngine.Vector3 GetLastMoveAcceleration(int slot, int index) { return default; }
		private static void INTERNAL_CALL_GetLastMoveAcceleration(int slot, int index, out global::UnityEngine.Vector3 value) { value = default; }
		public static global::UnityEngine.Vector3 GetLastMoveGyro(int slot, int index) { return default; }
		private static void INTERNAL_CALL_GetLastMoveGyro(int slot, int index, out global::UnityEngine.Vector3 value) { value = default; }
		public static int MoveGetButtons(int slot, int index) { return default; }
		public static int MoveGetAnalogButton(int slot, int index) { return default; }
		public static bool MoveIsConnected(int slot, int index) { return default; }
		public static int MoveSetVibration(int slot, int index, int motor) { return default; }
		public static int MoveSetLightSphere(int slot, int index, int red, int green, int blue) { return default; }
		public static int MoveGetUsersMoveHandles(int maxNumberControllers, int[] primaryHandles, int[] secondaryHandles) { return default; }
		public static int MoveGetUsersMoveHandles(int maxNumberControllers, int[] primaryHandles) { return default; }
		public static int MoveGetUsersMoveHandles(int maxNumberControllers) { return default; }
		public static global::System.IntPtr MoveGetControllerInputForTracking() { return default; }
		private static void INTERNAL_CALL_MoveGetControllerInputForTracking(out global::System.IntPtr value) { value = default; }
		public static int MouseGetButtons(int slot, int index) { return default; }
		public static bool MouseIsConnected(int slot, int index) { return default; }
		public static global::UnityEngine.Vector2 MouseGetPosition(int slot, int index) { return default; }
		private static void INTERNAL_CALL_MouseGetPosition(int slot, int index, out global::UnityEngine.Vector2 value) { value = default; }
		public static bool MouseIsUIFocused(int slot, int index) { return default; }
		public static void MouseSetUIFocused(int slot, int index, bool focus) { }

		public enum ConnectionType : int
		{
			Local = 0,
			RemoteVita = 1,
			RemoteDualshock4 = 2,
		}

		public delegate void UserServiceEventDelegate(uint eventtype, uint userid);

		public struct LoggedInUser
		{
			public int status;
			public bool primaryUser;
			public int userId;
			public int color;
			public string userName;
			public int padHandle;
			public int move0Handle;
			public int move1Handle;
		}
	}
}
