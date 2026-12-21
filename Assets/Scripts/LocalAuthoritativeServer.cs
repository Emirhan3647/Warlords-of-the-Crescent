using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class LocalAuthoritativeServer : MonoBehaviour
{
    public const int GRID_SIZE = 10;
    public const float TURN_DURATION = 45f; // Sadece üst bilgi göstergesi için
    public const int MAX_ROUNDS = 30;

    // Oyuncu Profili (PostgreSQL users & user_unit_unlocks karşılığı)
    public int PlayerGold { get; private set; } = 250;
    public int PlayerMMR { get; private set; } = 1000;
    public HashSet<string> UnlockedUnits { get; private set; } = new HashSet<string> { "Infantry" };

    // Birlik Konfigürasyonları (unit_configs tablosu karşılığı)
    public readonly Dictionary<string, UnitConfigData> UnitConfigs = new Dictionary<string, UnitConfigData>
    {
        { "Infantry", new UnitConfigData { unitType = "Infantry", maxHp = 120, attackDamage = 35, moveRange = 2, attackRange = 1, unlockCostGold = 0 } },
        { "Archer",   new UnitConfigData { unitType = "Archer",   maxHp = 80,  attackDamage = 30, moveRange = 2, attackRange = 3, unlockCostGold = 100 } },
        { "Cavalry",  new UnitConfigData { unitType = "Cavalry",  maxHp = 100, attackDamage = 40, moveRange = 4, attackRange = 1, unlockCostGold = 150 } }
    };

    public MatchSnapshot State { get; private set; } = new MatchSnapshot();
    public bool VsAIMode { get; private set; } = true;

    public event Action<MatchSnapshot> OnStateUpdated;
    public event Action<string, string> OnAttackVisual; // attackerId, targetId
    public event Action<string> OnServerNotification;

    private bool isExecutingAI = false;

    // UC-4: Koşullu Atomik Altın Kontrolü ile Birlik Kilidi Açma
    public bool TryUnlockUnit(string unitType)
    {
        if (!UnitConfigs.TryGetValue(unitType, out var cfg)) return false;
        if (UnlockedUnits.Contains(unitType)) return false;

        if (PlayerGold < cfg.unlockCostGold)
        {
            OnServerNotification?.Invoke($"Yetersiz Altın! Gereken: {cfg.unlockCostGold}G");
            return false;
        }

        PlayerGold -= cfg.unlockCostGold;
        UnlockedUnits.Add(unitType);
        OnServerNotification?.Invoke($"{unitType} kilidi açıldı! (-{cfg.unlockCostGold}G)");
        return true;
    }

    // UC-2: Maç Başlatma (Lobide seçilen ordularla)
    public void StartMatch(bool vsAI, List<string> p1Draft = null, List<string> p2Draft = null)
    {
        VsAIMode = vsAI;
        isExecutingAI = false;
        State = new MatchSnapshot
        {
            status = MatchStatus.InProgress,
            currentTurnOwnerId = "player_1",
            roundNumber = 1,
            turnTimeRemaining = TURN_DURATION,
            obstacles = new List<(int, int)> { (4, 4), (5, 5), (2, 5), (7, 4) }
        };

        (int x, int y)[] p1Spawns = { (3, 1), (6, 1), (4, 0), (5, 0) };
        (int x, int y)[] p2Spawns = { (3, 8), (6, 8), (5, 9), (4, 9) };

        // Oyuncu 1 Ordusu
        if (p1Draft != null && p1Draft.Count > 0)
        {
            for (int i = 0; i < p1Draft.Count && i < p1Spawns.Length; i++)
            {
                string type = p1Draft[i];
                if (VsAIMode && !UnlockedUnits.Contains(type)) type = "Infantry";
                if (!UnitConfigs.ContainsKey(type)) type = "Infantry";
                SpawnUnitInternal($"p1_{type.ToLower()}_{i + 1}", "player_1", type, p1Spawns[i].x, p1Spawns[i].y);
            }
        }
        else
        {
            SpawnUnitInternal("p1_inf_1", "player_1", "Infantry", 3, 1);
            SpawnUnitInternal("p1_inf_2", "player_1", "Infantry", 6, 1);
            if (!VsAIMode || UnlockedUnits.Contains("Archer"))
                SpawnUnitInternal("p1_arc_1", "player_1", "Archer", 4, 0);
            if (!VsAIMode || UnlockedUnits.Contains("Cavalry"))
                SpawnUnitInternal("p1_cav_1", "player_1", "Cavalry", 5, 0);
        }

        // Oyuncu 2 (Rakip / AI) Ordusu
        if (p2Draft != null && p2Draft.Count > 0)
        {
            for (int i = 0; i < p2Draft.Count && i < p2Spawns.Length; i++)
            {
                string type = UnitConfigs.ContainsKey(p2Draft[i]) ? p2Draft[i] : "Infantry";
                SpawnUnitInternal($"p2_{type.ToLower()}_{i + 1}", "player_2", type, p2Spawns[i].x, p2Spawns[i].y);
            }
        }
        else
        {
            SpawnUnitInternal("p2_inf_1", "player_2", "Infantry", 3, 8);
            SpawnUnitInternal("p2_inf_2", "player_2", "Infantry", 6, 8);
            SpawnUnitInternal("p2_arc_1", "player_2", "Archer", 5, 9);
            SpawnUnitInternal("p2_cav_1", "player_2", "Cavalry", 4, 9);
        }

        OnStateUpdated?.Invoke(State);
    }

    private void SpawnUnitInternal(string id, string owner, string type, int x, int y)
    {
        var cfg = UnitConfigs[type];
        State.units.Add(new BattleUnitData
        {
            unitId = id,
            ownerId = owner,
            unitType = type,
            x = x,
            y = y,
            currentHp = cfg.maxHp,
            maxHp = cfg.maxHp,
            attackDamage = cfg.attackDamage,
            moveRange = cfg.moveRange,
            attackRange = cfg.attackRange
        });
    }

    // UC-3: Sunucu Otoriteli Hareket Doğrulama (Tur başına birlik başına tek hamle: hareket VEYA saldırı)
    public bool RequestMove(string requesterId, string unitId, int targetX, int targetY)
    {
        if (State.status != MatchStatus.InProgress || State.currentTurnOwnerId != requesterId) return false;

        var unit = State.units.FirstOrDefault(u => u.unitId == unitId && u.ownerId == requesterId);
        if (unit == null || unit.hasMoved || unit.hasAttacked) return false;

        if (!GetValidMoveTiles(unit).Contains((targetX, targetY))) return false;

        unit.x = targetX;
        unit.y = targetY;
        unit.hasMoved = true;
        unit.hasAttacked = true;

        if (!isExecutingAI && TryAutoEndTurn(requesterId))
        {
            return true;
        }

        OnStateUpdated?.Invoke(State);
        return true;
    }

    // UC-3: Sunucu Otoriteli Saldırı Doğrulama
    public bool RequestAttack(string requesterId, string attackerId, string targetUnitId)
    {
        if (State.status != MatchStatus.InProgress || State.currentTurnOwnerId != requesterId) return false;

        var attacker = State.units.FirstOrDefault(u => u.unitId == attackerId && u.ownerId == requesterId);
        var target = State.units.FirstOrDefault(u => u.unitId == targetUnitId && u.ownerId != requesterId);
        if (attacker == null || target == null || attacker.hasMoved || attacker.hasAttacked) return false;

        int dist = Mathf.Abs(attacker.x - target.x) + Mathf.Abs(attacker.y - target.y);
        if (dist > attacker.attackRange) return false;

        attacker.hasMoved = true;
        attacker.hasAttacked = true;
        target.currentHp -= attacker.attackDamage;

        OnAttackVisual?.Invoke(attacker.unitId, target.unitId);

        if (target.currentHp <= 0)
        {
            State.units.Remove(target);
        }

        CheckWinCondition();
        if (State.status == MatchStatus.Finished)
        {
            return true;
        }

        if (!isExecutingAI && TryAutoEndTurn(requesterId))
        {
            return true;
        }

        OnStateUpdated?.Invoke(State);
        return true;
    }

    // Tüm birlikler hamlesini tamamladıysa süre beklemeden sırayı anında geçirir
    private bool TryAutoEndTurn(string ownerId)
    {
        if (State.status != MatchStatus.InProgress || State.currentTurnOwnerId != ownerId) return false;

        bool hasAnyActionLeft = State.units.Any(u =>
            u.ownerId == ownerId &&
            !u.hasMoved &&
            !u.hasAttacked &&
            (GetValidMoveTiles(u).Count > 0 || GetValidAttackTargets(u).Count > 0)
        );

        if (!hasAnyActionLeft)
        {
            RequestEndTurn(ownerId);
            return true;
        }

        return false;
    }

    public void RequestEndTurn(string requesterId)
    {
        if (State.status != MatchStatus.InProgress || State.currentTurnOwnerId != requesterId) return;

        if (State.currentTurnOwnerId == "player_2")
        {
            State.roundNumber++;
            if (State.roundNumber > MAX_ROUNDS)
            {
                FinishMatch("DRAW", "30 Tur Tamamlandı (Beraberlik)");
                return;
            }
        }

        State.currentTurnOwnerId = State.currentTurnOwnerId == "player_1" ? "player_2" : "player_1";
        State.turnTimeRemaining = TURN_DURATION;

        foreach (var u in State.units)
        {
            u.hasMoved = false;
            u.hasAttacked = false;
        }

        if (VsAIMode && State.currentTurnOwnerId == "player_2")
        {
            ExecuteAllAITurnsInstantly();
            return;
        }

        OnStateUpdated?.Invoke(State);
    }

    public void RequestSurrender(string requesterId)
    {
        if (State.status != MatchStatus.InProgress) return;
        string winner = requesterId == "player_1" ? "player_2" : "player_1";
        FinishMatch(winner, "Teslim Olma (Surrender)");
    }

    public List<(int x, int y)> GetValidMoveTiles(BattleUnitData unit)
    {
        var valid = new List<(int x, int y)>();
        if (unit.hasMoved || unit.hasAttacked) return valid;

        for (int x = 0; x < GRID_SIZE; x++)
        {
            for (int y = 0; y < GRID_SIZE; y++)
            {
                int dist = Mathf.Abs(unit.x - x) + Mathf.Abs(unit.y - y);
                if (dist == 0 || dist > unit.moveRange) continue;
                if (State.obstacles.Contains((x, y))) continue;
                if (State.units.Any(u => u.x == x && u.y == y)) continue;
                valid.Add((x, y));
            }
        }
        return valid;
    }

    public List<BattleUnitData> GetValidAttackTargets(BattleUnitData unit)
    {
        if (unit.hasMoved || unit.hasAttacked) return new List<BattleUnitData>();
        return State.units.Where(u => u.ownerId != unit.ownerId &&
            (Mathf.Abs(unit.x - u.x) + Mathf.Abs(unit.y - u.y)) <= unit.attackRange).ToList();
    }

    private void CheckWinCondition()
    {
        bool p1Alive = State.units.Any(u => u.ownerId == "player_1");
        bool p2Alive = State.units.Any(u => u.ownerId == "player_2");

        if (!p2Alive) FinishMatch("player_1", "Tüm Rakip Birlikler Yok Edildi!");
        else if (!p1Alive) FinishMatch("player_2", "Ordun Yok Edildi!");
    }

    private void FinishMatch(string winnerId, string reason)
    {
        isExecutingAI = false;
        State.status = MatchStatus.Finished;
        State.winnerId = winnerId;
        State.endReason = reason;

        if (winnerId == "player_1")
        {
            PlayerGold += 60;
            PlayerMMR += 25;
        }
        else if (winnerId == "player_2")
        {
            PlayerGold += 15;
            PlayerMMR = Mathf.Max(0, PlayerMMR - 15);
        }
        else
        {
            PlayerGold += 30;
        }

        OnStateUpdated?.Invoke(State);
    }

    private void Update()
    {
        if (State.status != MatchStatus.InProgress || isExecutingAI) return;

        State.turnTimeRemaining = Mathf.Max(0f, State.turnTimeRemaining - Time.deltaTime);
        if (State.turnTimeRemaining <= 0f)
        {
            RequestEndTurn(State.currentTurnOwnerId);
        }
    }

    private void ExecuteAllAITurnsInstantly()
    {
        isExecutingAI = true;
        var aiUnits = State.units.Where(u => u.ownerId == "player_2").ToList();

        foreach (var unit in aiUnits)
        {
            if (State.status != MatchStatus.InProgress)
            {
                isExecutingAI = false;
                return;
            }
            if (!State.units.Contains(unit)) continue;

            var targets = GetValidAttackTargets(unit);
            if (targets.Count > 0)
            {
                RequestAttack("player_2", unit.unitId, targets[0].unitId);
                continue;
            }

            var moves = GetValidMoveTiles(unit);
            var enemies = State.units.Where(u => u.ownerId == "player_1").ToList();
            if (moves.Count > 0 && enemies.Count > 0)
            {
                var bestMove = moves.OrderBy(m => enemies.Min(e => Mathf.Abs(m.x - e.x) + Mathf.Abs(m.y - e.y))).First();
                RequestMove("player_2", unit.unitId, bestMove.x, bestMove.y);
            }
        }

        isExecutingAI = false;

        if (State.status == MatchStatus.InProgress && State.currentTurnOwnerId == "player_2")
        {
            RequestEndTurn("player_2");
        }
    }
}