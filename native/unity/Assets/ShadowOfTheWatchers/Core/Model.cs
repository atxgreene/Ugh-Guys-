using System;
using System.Collections.Generic;

namespace Watchers.Core
{
    [Serializable]
    public struct Point
    {
        public float x, z;
        public Point(float x, float z)
        {
            this.x = x;
            this.z = z;
        }

        public static float Distance(Point a, Point b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return (float)Math.Sqrt(x * x + z * z);
        }

        public static Point operator +(Point a, Point b)
        {
            return new Point(a.x + b.x, a.z + b.z);
        }
    }

    [Serializable]
    public class Wallet
    {
        public float grain, timber, bronze, favor, knowledge;
        public float Get(int type)
        {
            switch (type)
            {
                case 0:
                    return grain;
                case 1:
                    return timber;
                case 2:
                    return bronze;
                case 3:
                    return favor;
                default:
                    return knowledge;
            }
        }

        public void Add(int type, float value)
        {
            switch (type)
            {
                case 0:
                    grain += value;
                    break;
                case 1:
                    timber += value;
                    break;
                case 2:
                    bronze += value;
                    break;
                case 3:
                    favor += value;
                    break;
                default:
                    knowledge += value;
                    break;
            }
        }

        public bool CanPay(Wallet cost)
        {
            for (int i = 0; i < 5; i++)
                if (Get(i) + 0.0001f < cost.Get(i))
                    return false;
            return true;
        }

        public bool Pay(Wallet cost)
        {
            if (!CanPay(cost))
                return false;
            for (int i = 0; i < 5; i++)
                Add(i, -cost.Get(i));
            return true;
        }
    }

    [Serializable]
    public class Bonus
    {
        public string tag;
        public float multiplier;
    }

    [Serializable]
    public class Definition
    {
        public string id, name, faction, model, requires, trainedAt;
        public bool building, worker, hero, main, dropoff;
        public Wallet cost = new Wallet();
        public float hp, damage, range, cooldown, armor, speed, radius, sight, buildTime, favorRate, aoe;
        public int size, supply, supplyProvided;
        public string[] trains = new string[0], tags = new string[0];
        public Bonus[] bonuses = new Bonus[0];
        public string abilityName, abilityType;
        public float abilityCooldown, abilityDuration, abilityRadius, abilityDamage, buffArmor, buffSpeed, buffDamage;
        public bool firstHit;
    }

    [Serializable]
    public class Catalog
    {
        public Definition[] definitions;
        public Definition Get(string id)
        {
            foreach (var d in definitions)
                if (d.id == id)
                    return d;
            throw new ArgumentException("Unknown definition: " + id);
        }

        public bool Contains(string id)
        {
            foreach (var d in definitions)
                if (d.id == id)
                    return true;
            return false;
        }
    }

    public enum Order
    {
        Idle,
        Move,
        AttackMove,
        Attack,
        Gather,
        Build,
        Hold
    }

    [Serializable]
    public class Actor
    {
        public int id, owner, target;
        public string key, pathChoice = "";
        public Point pos, goal, rally;
        public float hp, construction, attackTimer, abilityTimer, buffTimer, workTimer, carry;
        public int carryType, level = 1, xp, pathIndex, pathRevision = -1;
        public bool returning, complete;
        public Order order;
        public List<Point> path = new List<Point>();
        public float retryTimer, production;
        public List<string> queue = new List<string>();
        public bool Alive
        {
            get
            {
                return hp > 0;
            }
        }
    }

    [Serializable]
    public class ResourceNode
    {
        public int id, type;
        public Point pos;
        public float amount;
    }

    [Serializable]
    public class PlayerState
    {
        public string faction;
        public Wallet resources = new Wallet();
        public float riteTimer, boostTimer, researchTimer;
        public bool weapons;
        public int researchBuilding;
    }

    [Serializable]
    public class Snapshot
    {
        public int version = 1, seed, nextId, winner = -1;
        public float time, aiTimer, waveTimer;
        public bool aiEnabled = true;
        public List<Actor> actors = new List<Actor>();
        public List<ResourceNode> nodes = new List<ResourceNode>();
        public PlayerState[] players;
        public bool[] explored;
        // Optional in existing v1 saves; restored by RiverStory.Normalize.
        public ChronicleState chronicle;
    }

    public struct BattleEvent
    {
        public string kind;
        public Point from, to;
        public int owner;
        public BattleEvent(string kind, Point from, Point to, int owner)
        {
            this.kind = kind;
            this.from = from;
            this.to = to;
            this.owner = owner;
        }
    }
}
