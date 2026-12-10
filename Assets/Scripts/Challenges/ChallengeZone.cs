using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// One mini-game pocket. Starts when Sammy enters its trigger; the pocket's own
/// script calls Complete() or Fail(). Failing is soft: quick fade, back to the
/// last checkpoint, carry on.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ChallengeZone : MonoBehaviour
{
    public enum State { Waiting, Active, Completed }

    [Tooltip("Opens when the challenge is completed (optional).")]
    public ChallengeGate exitGate;

    public UnityEvent OnStarted;
    public UnityEvent OnCompleted;
    public UnityEvent OnFailed;

    public State CurrentState { get; private set; } = State.Waiting;
    public PlayerController Player { get; private set; }

    void Reset() => GetComponent<BoxCollider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (CurrentState != State.Waiting || !other.TryGetComponent(out PlayerController player)) return;
        Player = player;
        CurrentState = State.Active;
        Debug.Log($"[Challenge] {name} started.");
        OnStarted?.Invoke();
    }

    public void Complete()
    {
        if (CurrentState != State.Active) return;
        CurrentState = State.Completed;
        Debug.Log($"[Challenge] {name} completed.");
        if (Juice.Instance != null) Juice.Instance.Success(Player.transform.position);
        if (exitGate != null) exitGate.Open();
        OnCompleted?.Invoke();
    }

    public void Fail()
    {
        if (CurrentState != State.Active) return;
        Debug.Log($"[Challenge] {name} failed, back to the checkpoint.");
        SoftRespawn.Send(Player, () => OnFailed?.Invoke());
    }
}
