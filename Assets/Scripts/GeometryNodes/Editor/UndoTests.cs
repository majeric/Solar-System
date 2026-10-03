using UnityEditor;

namespace GeometryNodes.Editor
{
	/// Undo steps for tests on Unity's one global undo stack, which other agents' editor work and Create Examples
	/// share: records left pending by others are flushed before the step, and anything recorded during it is folded
	/// into the step's own group, so PerformUndo straight after End always undoes the step (Undo.ClearAll would wipe
	/// Majeric's own history).
	public static class UndoTests
	{
		/// Starts an undo step of its own; returns its group for End
		public static int Begin()
		{
			Undo.FlushUndoRecordObjects();
			Undo.IncrementCurrentGroup();
			return Undo.GetCurrentGroup();
		}

		/// Ends the step: everything recorded since Begin becomes one undo group, the newest on the stack
		public static void End(int group)
		{
			Undo.FlushUndoRecordObjects();
			Undo.CollapseUndoOperations(group);
			Undo.IncrementCurrentGroup();
		}
	}
}
