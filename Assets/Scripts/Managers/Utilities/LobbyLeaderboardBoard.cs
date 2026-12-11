using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class LobbyLeaderboardBoard : MonoBehaviour
{
    [Header("Referencias UI del Cartel")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI listText;

    [Header("Ajustes")]
    [SerializeField] private string boardTitle = "CLASIFICACIÓN DEL LOBBY";
    [SerializeField] private int maxEntriesToShow = 10;
    [SerializeField] private float refreshInterval = 0.5f;

    private float nextRefreshTime;
    private readonly StringBuilder sb = new StringBuilder(256);

    private struct Entry
    {
        public ulong clientId;
        public string name;
        public int score;
    }

    private readonly List<Entry> entries = new List<Entry>(16);

    private void Start()
    {
        if (titleText != null)
        {
            titleText.text = boardTitle;
        }

        RefreshBoard();
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextRefreshTime)
        {
            RefreshBoard();
            nextRefreshTime = Time.unscaledTime + refreshInterval;
        }
    }

    public void RefreshBoard()
    {
        if (listText == null) return;

        entries.Clear();

        if (GameManager.Instance != null && GameManager.Instance.leaderboard != null)
        {
            var board = GameManager.Instance.leaderboard;
            for (int i = 0; i < board.Count; i++)
            {
                var item = board[i];
                string displayName = item.playerName.Length > 0
                    ? item.playerName.ToString()
                    : $"Player {item.clientId}";

                entries.Add(new Entry
                {
                    clientId = item.clientId,
                    name = displayName,
                    score = item.score
                });
            }
        }

        // Ordenamos de mayor a menor puntuación
        entries.Sort((a, b) =>
        {
            int cmp = b.score.CompareTo(a.score);
            if (cmp != 0) return cmp;
            return a.clientId.CompareTo(b.clientId);
        });

        sb.Clear();

        if (entries.Count == 0)
        {
            sb.AppendLine("Esperando jugadores...");
        }
        else
        {
            int count = Mathf.Min(entries.Count, maxEntriesToShow);
            for (int i = 0; i < count; i++)
            {
                sb.AppendLine($"<b>#{i + 1}</b>  {entries[i].name}  —  <color=#FFD700>{entries[i].score} pts</color>");
            }
        }

        listText.text = sb.ToString();
    }
}
