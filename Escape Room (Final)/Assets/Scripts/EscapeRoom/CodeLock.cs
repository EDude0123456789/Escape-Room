using UnityEngine;
using UnityEngine.Events;

// A lock that opens with a typed word or number (word lock / keypad).
public class CodeLock : Interactable
{
    public string puzzleId;
    public string lockName = "Lock";
    [TextArea] public string instructions;
    public string answer;
    public bool digitsOnly;
    [TextArea] public string solvedMessage;
    public Transform lid;              // optional part that swings open
    public Vector3 lidOpenEuler = new Vector3(-80f, 0f, 0f);
    public UnityEvent onSolved;

    bool solved;

    public override string Prompt => solved ? lockName + " (open)" : "Use " + lockName;

    public override void Interact()
    {
        if (solved)
        {
            HUD.Toast("It's already open.");
            return;
        }
        HUD.ShowCodeEntry(lockName, instructions, answer.Length, digitsOnly, Check);
    }

    bool Check(string attempt)
    {
        if (attempt != answer.ToUpperInvariant()) return false;
        solved = true;
        if (lid != null) lid.localRotation *= Quaternion.Euler(lidOpenEuler);
        EscapeRoomManager.Instance.SolvePuzzle(puzzleId, solvedMessage);
        onSolved?.Invoke();
        return true;
    }
}
