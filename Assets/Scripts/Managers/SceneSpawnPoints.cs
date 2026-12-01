using UnityEngine;

public class SceneSpawnPoints : MonoBehaviour
{
    [Header("Spawns Generales (Otros Minijuegos)")]
    public Transform[] spawnPoints;

    [Header("Spawns por Equipo (Capture the Flag)")]
    public Transform[] team0SpawnPoints;
    public Transform[] team1SpawnPoints;

    public Transform[] GetSpawnsForTeam(int teamId)
    {
        if (teamId == 0 && team0SpawnPoints != null && team0SpawnPoints.Length > 0)
            return team0SpawnPoints;

        if (teamId == 1 && team1SpawnPoints != null && team1SpawnPoints.Length > 0)
            return team1SpawnPoints;

        return spawnPoints;
    }
}