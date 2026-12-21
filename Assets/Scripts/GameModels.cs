using System;
using System.Collections.Generic;

[Serializable]
public class UnitConfigData
{
    public string unitType;       // "Infantry", "Archer", "Cavalry"
    public int maxHp;
    public int attackDamage;
    public int moveRange;
    public int attackRange;
    public int unlockCostGold;  // unit_configs.unlock_cost_gold
}

[Serializable]
public class BattleUnitData
{
    public string unitId;
    public string ownerId;        // "player_1" veya "player_2"
    public string unitType;
    public int x;
    public int y;
    public int currentHp;
    public int maxHp;
    public int attackDamage;
    public int moveRange;
    public int attackRange;
    public bool hasMoved;
    public bool hasAttacked;
}

public enum MatchStatus
{
    Lobby,
    InProgress,
    Finished
}

public class MatchSnapshot
{
    public MatchStatus status;
    public string currentTurnOwnerId;
    public int roundNumber;
    public float turnTimeRemaining;
    public string winnerId;
    public string endReason;
    public List<BattleUnitData> units = new List<BattleUnitData>();
    public List<(int x, int y)> obstacles = new List<(int x, int y)>();
}