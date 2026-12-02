using UnityEngine;

[RequireComponent(typeof(Collider))]
public class GoalZoneTrigger : MonoBehaviour
{
    [Tooltip("0 = Equipo A anota aquí, 1 = Equipo B anota aquí")]
    [SerializeField] private int scoringTeamId = 0;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (FootballMode.Instance == null || !FootballMode.Instance.IsServer) return;

        GiantFootballBall ball = other.GetComponent<GiantFootballBall>();
        if (ball == null)
        {
            ball = other.GetComponentInParent<GiantFootballBall>();
        }

        if (ball != null)
        {
            FootballMode.Instance.RegisterGoalServer(scoringTeamId);
        }
    }
}