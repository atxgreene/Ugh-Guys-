using System;
using System.Collections.Generic;

namespace Watchers.Core
{
    // Pure C# simulation. Unity owns the clock, input, rendering, and JSON adapter.
    // Commands validate ownership and costs here, before changing state.
    public sealed class Battle
    {
        public const float Tick = .05f;
        public readonly Catalog Data;
        public readonly Snapshot State;
        public readonly Navigation Nav = new Navigation();
        public readonly List<BattleEvent> Events = new List<BattleEvent>();
        public readonly bool[] Visible = new bool[Navigation.Size * Navigation.Size];
        readonly Dictionary<int, Actor> actors = new Dictionary<int, Actor>();
        readonly Dictionary<int, List<Actor>> spatial = new Dictionary<int, List<Actor>>();
        readonly List<Actor> nearby = new List<Actor>();
        float fogTimer;
        public string LastError { get; private set; }

        public bool Over
        {
            get
            {
                return State.winner >= 0;
            }
        }

        static readonly int[] XpThresholds =
        {
            0,
            12,
            30,
            56,
            92
        };
        public Battle(Catalog data, int seed = 71002) : this(data, NewSnapshot(seed))
        {
            SeedBattlefield();
        }

        public Battle(Catalog data, Snapshot snapshot)
        {
            Data = data;
            State = snapshot;
            ValidateSnapshot();
            RiverStory.Normalize(State);
            foreach (var a in State.actors)
                actors.Add(a.id, a);
            Nav.Rebuild(State.actors, Data);
            RebuildSpatial();
            UpdateFog();
        }

        static Snapshot NewSnapshot(int seed)
        {
            return new Snapshot
            {
                seed = seed,
                nextId = 1,
                waveTimer = 65,
                players = new[]
                {
                    new PlayerState
                    {
                        faction = "covenant",
                        resources = new Wallet
                        {
                            grain = 300,
                            timber = 200,
                            bronze = 100
                        }
                    },
                    new PlayerState
                    {
                        faction = "nephilim",
                        resources = new Wallet
                        {
                            grain = 300,
                            timber = 200,
                            bronze = 100
                        }
                    }
                },
                explored = new bool[Navigation.Size * Navigation.Size]
            };
        }

        void ValidateSnapshot()
        {
            if (State == null || State.version != 1 || State.players == null || State.players.Length != 2 || State.actors == null || State.nodes == null)
                throw new ArgumentException("Unsupported or incomplete save file.");
            if (State.explored == null || State.explored.Length != Visible.Length)
                throw new ArgumentException("Invalid fog data.");
            var ids = new HashSet<int>();
            int max = 0;
            foreach (var a in State.actors)
            {
                if (a == null || !Data.Contains(a.key) || a.owner < 0 || a.owner > 1 || a.id < 1 || !ids.Add(a.id) || !Finite(a.pos.x) || !Finite(a.pos.z) || !Finite(a.hp))
                    throw new ArgumentException("Invalid actor in save.");
                if (a.path == null || a.queue == null || a.level < 1 || a.level > 5)
                    throw new ArgumentException("Invalid actor state.");
                foreach (string key in a.queue)
                    if (!Data.Contains(key) || Data.Get(key).building)
                        throw new ArgumentException("Invalid production queue.");
                max = Math.Max(max, a.id);
            }

            foreach (var n in State.nodes)
            {
                if (n == null || n.id < 1 || !ids.Add(n.id) || n.type < 0 || n.type > 4 || !Finite(n.amount) || n.amount < 0)
                    throw new ArgumentException("Invalid resource node.");
                max = Math.Max(max, n.id);
            }

            foreach (var p in State.players)
            {
                if (p == null || p.resources == null)
                    throw new ArgumentException("Invalid player.");
                for (int i = 0; i < 5; i++)
                    if (!Finite(p.resources.Get(i)) || p.resources.Get(i) < -.01f)
                        throw new ArgumentException("Invalid resources.");
            }

            State.nextId = Math.Max(State.nextId, max + 1);
        }

        static bool Finite(float n)
        {
            return !float.IsNaN(n) && !float.IsInfinity(n);
        }

        void SeedBattlefield()
        {
            Spawn(0, "city_center", new Point(22, 24));
            Spawn(1, "clan_hearth", new Point(104, 100));
            for (int o = 0; o < 2; o++)
            {
                var home = Home(o).pos;
                for (int i = 0; i < 5; i++)
                    Spawn(o, o == 0 ? "laborer" : "thrall", home + new Point(-7 + i * 2, 7));
                AddNode(0, home + new Point(-12, 8), 1500);
                AddNode(1, home + new Point(12, 8), 1200);
                AddNode(2, home + new Point(9, -12), 1400);
            }

            AddNode(0, new Point(52, 45), 1800);
            AddNode(1, new Point(75, 65), 1600);
            AddNode(2, new Point(60, 83), 1600);
            Spawn(0, "spearman", new Point(29, 33));
            Spawn(0, "archer", new Point(32, 33));
            Spawn(1, "raider", new Point(94, 90));
            Spawn(1, "raider", new Point(99, 90));
            Nav.Rebuild(State.actors, Data);
            RebuildSpatial();
            UpdateFog();
        }

        public Actor Spawn(int owner, string key, Point pos, bool complete = true)
        {
            var d = Data.Get(key);
            var a = new Actor
            {
                id = State.nextId++,
                owner = owner,
                key = key,
                pos = pos,
                goal = pos,
                rally = pos + new Point(0, d.radius + 4),
                hp = complete ? d.hp : d.hp * .1f,
                complete = complete,
                construction = complete ? d.buildTime : 0
            };
            State.actors.Add(a);
            actors.Add(a.id, a);
            if (d.building)
                Nav.Rebuild(State.actors, Data);
            return a;
        }

        public ResourceNode AddNode(int type, Point pos, float amount)
        {
            var n = new ResourceNode
            {
                id = State.nextId++,
                type = type,
                pos = pos,
                amount = amount
            };
            State.nodes.Add(n);
            return n;
        }

        public Actor Get(int id)
        {
            Actor a;
            return actors.TryGetValue(id, out a) && a.Alive ? a : null;
        }

        public ResourceNode Node(int id)
        {
            return State.nodes.Find(n => n.id == id);
        }

        public Actor Home(int owner)
        {
            return State.actors.Find(a => a.owner == owner && a.Alive && Data.Get(a.key).main);
        }

        public Definition Def(Actor a)
        {
            return Data.Get(a.key);
        }

        public float MaxHp(Actor a)
        {
            float hp = Def(a).hp;
            for (int i = 1; i < a.level; i++)
                hp = (float)Math.Round(hp * 1.15);
            return hp;
        }

        public int Supply(int owner)
        {
            int n = 0;
            foreach (var a in State.actors)
                if (a.Alive && a.owner == owner)
                {
                    n += Def(a).supply;
                    foreach (var key in a.queue)
                        n += Data.Get(key).supply;
                }

            return n;
        }

        public int Capacity(int owner)
        {
            int n = 0;
            foreach (var a in State.actors)
                if (a.Alive && a.owner == owner && a.complete)
                    n += Def(a).supplyProvided;
            return Math.Min(80, n);
        }

        public bool Has(int owner, string key)
        {
            return string.IsNullOrEmpty(key) || State.actors.Exists(a => a.Alive && a.complete && a.owner == owner && a.key == key);
        }

        bool Fail(string message)
        {
            LastError = message;
            return false;
        }

        bool Own(int owner, Actor a)
        {
            return !Over && a != null && a.Alive && a.owner == owner;
        }

        public bool VisibleAt(Point pos)
        {
            return Visible[Navigation.Index(pos)];
        }

        public bool Train(int owner, int building, string key)
        {
            var b = Get(building);
            if (!Own(owner, b) || !b.complete || !Data.Contains(key))
                return Fail("Select a completed production building.");
            var d = Data.Get(key);
            if (Array.IndexOf(Def(b).trains, key) < 0 || d.building || d.faction != State.players[owner].faction)
                return Fail("This building cannot train that unit.");
            if (!Has(owner, d.requires))
                return Fail("Requires " + d.requires.Replace('_', ' ') + ".");
            if (b.queue.Count >= 5)
                return Fail("Training queue is full.");
            if (d.hero && State.actors.Exists(a => a.Alive && a.owner == owner && (Def(a).hero || a.queue.Contains(key))))
                return Fail("Only one Nimrod may serve at a time.");
            if (Supply(owner) + d.supply > Capacity(owner))
                return Fail("Build more housing for supply.");
            if (!State.players[owner].resources.Pay(d.cost))
                return Fail("Insufficient resources.");
            b.queue.Add(key);
            LastError = null;
            return true;
        }

        public bool CancelTraining(int owner, int building)
        {
            var b = Get(building);
            if (!Own(owner, b) || b.queue.Count == 0)
                return false;
            int i = b.queue.Count - 1;
            var cost = Data.Get(b.queue[i]).cost;
            for (int k = 0; k < 5; k++)
                State.players[owner].resources.Add(k, cost.Get(k));
            b.queue.RemoveAt(i);
            if (b.queue.Count == 0)
                b.production = 0;
            return true;
        }

        public bool CanPlace(int owner, string key, Point pos, out Point snapped)
        {
            snapped = pos;
            if (Over || owner < 0 || owner > 1 || !Data.Contains(key) || !Finite(pos.x) || !Finite(pos.z))
                return false;
            var d = Data.Get(key);
            snapped = Nav.Snap(pos, d.size);
            if (!d.building || d.main || d.faction != State.players[owner].faction || !Has(owner, d.requires) || !Nav.Fits(snapped, d.size))
                return false;
            if (owner == 0 && !VisibleAt(snapped))
                return false;
            foreach (var a in State.actors)
                if (a.Alive && !Def(a).building && Math.Abs(a.pos.x - snapped.x) < d.size + Def(a).radius && Math.Abs(a.pos.z - snapped.z) < d.size + Def(a).radius)
                    return false;
            foreach (var n in State.nodes)
                if (n.amount > 0 && Math.Abs(n.pos.x - snapped.x) < d.size + 2 && Math.Abs(n.pos.z - snapped.z) < d.size + 2)
                    return false;
            return true;
        }

        public Actor Build(int owner, int worker, string key, Point pos)
        {
            var w = Get(worker);
            Point snapped;
            if (!Own(owner, w) || !Def(w).worker)
            {
                Fail("Select a laborer first.");
                return null;
            }

            if (!CanPlace(owner, key, pos, out snapped))
            {
                Fail("Cannot build here. Check space, visibility, and prerequisites.");
                return null;
            }

            if (!State.players[owner].resources.Pay(Data.Get(key).cost))
            {
                Fail("Insufficient resources.");
                return null;
            }

            var b = Spawn(owner, key, snapped, false);
            SetOrder(w, Order.Build, b.pos, b.id);
            LastError = null;
            return b;
        }

        public bool Issue(int owner, int id, Order order, Point destination, int target = 0)
        {
            var a = Get(id);
            if (!Own(owner, a) || !Finite(destination.x) || !Finite(destination.z))
                return false;
            if (Def(a).building)
            {
                a.rally = Nav.NearestOpen(destination);
                return true;
            }

            if (order == Order.Gather && (!Def(a).worker || Node(target) == null || Node(target).amount <= 0))
                return false;
            if (order == Order.Build && (!Def(a).worker || Get(target) == null || Get(target).owner != owner || !Def(Get(target)).building))
                return false;
            if (order == Order.Attack && (Get(target) == null || Get(target).owner == owner || (owner == 0 && !VisibleAt(Get(target).pos))))
                return false;
            SetOrder(a, order, destination, target);
            return true;
        }

        void SetOrder(Actor a, Order order, Point destination, int target = 0)
        {
            a.order = order;
            a.goal = destination;
            a.target = target;
            a.path.Clear();
            a.pathIndex = 0;
            a.retryTimer = 0;
            a.workTimer = 0;
        }

        public bool ChoosePath(int owner, int id, string path)
        {
            var a = Get(id);
            if (!Own(owner, a) || !Def(a).hero || a.level < 3 || a.pathChoice != "" || (path != "warden" && path != "judge"))
                return false;
            a.pathChoice = path;
            return true;
        }

        public bool Cast(int owner, int id)
        {
            var a = Get(id);
            if (!Own(owner, a) || a.abilityTimer > 0 || Def(a).abilityName == "")
                return false;
            var d = Def(a);
            a.abilityTimer = d.abilityCooldown * (a.pathChoice == "warden" && a.level >= 5 ? .75f : 1);
            if (d.abilityType == "self_buff")
                a.buffTimer = d.abilityDuration;
            else if (d.abilityType == "aoe_strike")
            {
                float radius = d.abilityRadius + (a.pathChoice == "judge" && a.level >= 5 ? 2 : 0);
                foreach (var e in State.actors.ToArray())
                    if (e.Alive && e.owner != owner && Point.Distance(a.pos, e.pos) <= radius + Def(e).radius)
                        Hit(a, e, Damage(a) * d.abilityDamage);
            }

            Events.Add(new BattleEvent("ability", a.pos, a.pos, a.owner));
            return true;
        }

        public bool Rite(int owner)
        {
            if (Over || owner < 0 || owner > 1 || Home(owner) == null || State.players[owner].riteTimer > 0)
                return false;
            var p = State.players[owner];
            p.riteTimer = 50;
            p.boostTimer = 10;
            p.resources.grain += 60;
            p.resources.favor += 35;
            if (p.faction == "covenant")
                foreach (var a in State.actors)
                    if (a.owner == owner && a.Alive && a.complete && Def(a).building)
                        a.hp = Math.Min(MaxHp(a), a.hp + 80);
            Events.Add(new BattleEvent("rite", Home(owner).pos, Home(owner).pos, owner));
            return true;
        }

        public bool ResearchWeapons(int owner, int building)
        {
            var a = Get(building);
            if (!Own(owner, a) || a.key != "foundry" || !a.complete)
                return false;
            var p = State.players[owner];
            if (p.weapons || p.researchTimer > 0)
                return Fail("Weapons are already researched or in progress.");
            if (!p.resources.Pay(new Wallet { bronze = 120, grain = 80 }))
                return Fail("Requires 120 bronze and 80 grain.");
            p.researchTimer = 25;
            p.researchBuilding = building;
            return true;
        }

        public void Step(float dt = Tick)
        {
            if (Over)
                return;
            if (dt <= 0 || dt > .25f)
                throw new ArgumentOutOfRangeException("dt");
            State.time += dt;
            foreach (var p in State.players)
            {
                p.riteTimer = Math.Max(0, p.riteTimer - dt);
                p.boostTimer = Math.Max(0, p.boostTimer - dt);
                if (p.researchTimer > 0)
                {
                    if (Get(p.researchBuilding) == null)
                    {
                        p.researchTimer = 0;
                        p.researchBuilding = 0;
                    }
                    else
                    {
                        p.researchTimer = Math.Max(0, p.researchTimer - dt);
                        if (p.researchTimer == 0)
                            p.weapons = true;
                    }
                }
            }

            RebuildSpatial();
            // Production may append units, so iterate a stable snapshot.
            foreach (var a in State.actors.ToArray())
                if (a.Alive)
                {
                    a.attackTimer = Math.Max(0, a.attackTimer - dt);
                    a.abilityTimer = Math.Max(0, a.abilityTimer - dt);
                    a.buffTimer = Math.Max(0, a.buffTimer - dt);
                    a.retryTimer = Math.Max(0, a.retryTimer - dt);
                    if (Def(a).building)
                        UpdateBuilding(a, dt);
                    else
                        UpdateUnit(a, dt);
                }

            if (State.aiEnabled)
            {
                State.aiTimer -= dt;
                State.waveTimer -= dt;
                if (State.aiTimer <= 0)
                {
                    State.aiTimer = 2;
                    UpdateAi();
                }
            }

            fogTimer -= dt;
            if (fogTimer <= 0)
            {
                fogTimer = .2f;
                UpdateFog();
            }

            if (Home(0) == null)
                State.winner = 1;
            else if (Home(1) == null)
                State.winner = 0;
            RiverStory.Step(this, dt);
        }

        void UpdateBuilding(Actor a, float dt)
        {
            if (!a.complete)
                return;
            var d = Def(a);
            var p = State.players[a.owner];
            p.resources.favor += d.favorRate * dt;
            if (a.queue.Count > 0)
            {
                a.production += dt * (p.faction == "nephilim" && p.boostTimer > 0 ? 1.5f : 1);
                var train = Data.Get(a.queue[0]);
                if (a.production >= train.buildTime)
                {
                    var u = Spawn(a.owner, train.id, Nav.NearestOpen(a.pos + new Point(0, d.radius + 2)));
                    SetOrder(u, Order.Move, a.rally);
                    a.queue.RemoveAt(0);
                    a.production = 0;
                    Events.Add(new BattleEvent("trained", u.pos, u.pos, u.owner));
                }
            }

            if (d.damage > 0)
            {
                var target = FindEnemy(a, d.range);
                if (target != null && a.attackTimer <= 0)
                    Attack(a, target);
            }
        }

        void UpdateUnit(Actor a, float dt)
        {
            var d = Def(a);
            if (a.order == Order.Gather)
            {
                Gather(a, dt);
                return;
            }

            if (a.order == Order.Build)
            {
                Construct(a, dt);
                return;
            }

            if (a.order == Order.Move)
            {
                if (Move(a, a.goal, .4f, dt))
                    a.order = Order.Idle;
                return;
            }

            Actor target = a.order == Order.Attack ? Get(a.target) : null;
            if (target != null && a.owner == 0 && !VisibleAt(target.pos))
            {
                target = null;
                a.target = 0;
                a.order = Order.Idle;
            }

            if (target == null && !d.worker)
                target = FindEnemy(a, a.order == Order.Hold ? d.range : 13);
            if (target != null)
            {
                float distance = Point.Distance(a.pos, target.pos) - Def(target).radius;
                if (distance <= d.range + d.radius)
                {
                    if (a.attackTimer <= 0)
                        Attack(a, target);
                }
                else if (a.order != Order.Hold)
                    Move(a, Approach(a, target.pos, Def(target).radius + d.range + d.radius - .2f), .35f, dt);
            }
            else if (a.order == Order.AttackMove)
            {
                if (Move(a, a.goal, .5f, dt))
                    a.order = Order.Idle;
            }
            else if (a.order == Order.Attack)
                a.order = Order.Idle;
        }

        Point Approach(Actor a, Point center, float range)
        {
            float dist = Math.Max(.01f, Point.Distance(a.pos, center));
            return Nav.NearestOpen(new Point(center.x + (a.pos.x - center.x) * range / dist, center.z + (a.pos.z - center.z) * range / dist));
        }

        void Gather(Actor a, float dt)
        {
            var n = Node(a.target);
            if (a.carry > 0 && (a.returning || n == null || n.amount <= 0))
            {
                var drop = ClosestDropoff(a);
                if (drop == null)
                {
                    a.order = Order.Idle;
                    return;
                }

                if (Point.Distance(a.pos, drop.pos) <= Def(drop).radius + 2.5f)
                {
                    State.players[a.owner].resources.Add(a.carryType, a.carry);
                    a.carry = 0;
                    a.returning = false;
                    a.path.Clear();
                }
                else
                    Move(a, Approach(a, drop.pos, Def(drop).radius + 1.5f), .5f, dt);
                return;
            }

            if (n == null || n.amount <= 0)
            {
                a.order = Order.Idle;
                return;
            }

            if (Point.Distance(a.pos, n.pos) > 2.5f)
            {
                Move(a, n.pos, 1.8f, dt);
                return;
            }

            int count = 0;
            foreach (var other in State.actors)
                if (other.Alive && other.owner == a.owner && other.order == Order.Gather && other.target == n.id && !other.returning)
                    count++;
            float saturation = count > 3 ? 3f / count : 1;
            a.workTimer += dt * (State.players[a.owner].boostTimer > 0 ? 1.35f : 1) * saturation;
            float duration = n.type == 0 ? 2.2f : n.type == 1 ? 2.4f : 2.6f;
            if (a.workTimer >= duration)
            {
                a.workTimer = 0;
                a.carry = Math.Min(10, n.amount);
                n.amount -= a.carry;
                a.carryType = n.type;
                a.returning = true;
                a.path.Clear();
            }
        }

        Actor ClosestDropoff(Actor a)
        {
            Actor best = null;
            float dist = float.MaxValue;
            foreach (var b in State.actors)
                if (b.Alive && b.owner == a.owner && b.complete && Def(b).dropoff)
                {
                    float d = Point.Distance(a.pos, b.pos);
                    if (d < dist)
                    {
                        dist = d;
                        best = b;
                    }
                }

            return best;
        }

        void Construct(Actor a, float dt)
        {
            var b = Get(a.target);
            if (b == null || b.complete)
            {
                a.order = Order.Idle;
                return;
            }

            if (Point.Distance(a.pos, b.pos) > Def(b).radius + 2.5f)
            {
                Move(a, Approach(a, b.pos, Def(b).radius + 1.5f), .5f, dt);
                return;
            }

            float old = b.construction;
            b.construction = Math.Min(Def(b).buildTime, b.construction + dt);
            b.hp = Math.Min(MaxHp(b), b.hp + (b.construction - old) / Def(b).buildTime * Def(b).hp * .9f);
            if (b.construction >= Def(b).buildTime)
            {
                b.complete = true;
                a.order = Order.Idle;
                Events.Add(new BattleEvent("built", b.pos, b.pos, b.owner));
            }
        }

        bool Move(Actor a, Point goal, float arrival, float dt)
        {
            if (Point.Distance(a.pos, goal) <= arrival)
                return true;
            if (a.pathRevision != Nav.Revision || a.pathIndex >= a.path.Count || (a.path.Count > 0 && Point.Distance(a.path[a.path.Count - 1], goal) > 3))
            {
                if (a.retryTimer > 0)
                    return false;
                a.path = Nav.FindPath(a.pos, goal);
                a.pathIndex = 0;
                a.pathRevision = Nav.Revision;
                a.retryTimer = .5f;
            }

            if (a.pathIndex >= a.path.Count)
                return false;
            Point next = a.path[a.pathIndex];
            float distance = Point.Distance(a.pos, next), speed = Def(a).speed * (a.buffTimer > 0 ? Def(a).buffSpeed : 1), step = speed * dt;
            if (distance <= step)
            {
                a.pos = next;
                a.pathIndex++;
                return a.pathIndex >= a.path.Count;
            }

            float x = (next.x - a.pos.x) / distance, z = (next.z - a.pos.z) / distance;
            // Gentle local separation. Buildings remain hard obstacles.
            Query(a.pos, 2, nearby);
            float sx = 0, sz = 0;
            foreach (var b in nearby)
                if (b.id != a.id && b.Alive && !Def(b).building)
                {
                    float d = Point.Distance(a.pos, b.pos), r = (Def(a).radius + Def(b).radius) * .8f;
                    if (d > .01f && d < r)
                    {
                        sx += (a.pos.x - b.pos.x) / d * (r - d);
                        sz += (a.pos.z - b.pos.z) / d * (r - d);
                    }
                }

            var candidate = new Point(a.pos.x + x * step + sx * dt * 2, a.pos.z + z * step + sz * dt * 2);
            if (Nav.IsOpen(candidate))
                a.pos = candidate;
            else
            {
                candidate = new Point(a.pos.x + x * step, a.pos.z + z * step);
                if (Nav.IsOpen(candidate))
                    a.pos = candidate;
                else
                {
                    a.path.Clear();
                    a.retryTimer = .2f;
                }
            }

            return false;
        }

        float Damage(Actor a)
        {
            var d = Def(a);
            return d.damage * (1 + (a.level - 1) * .14f) * (a.pathChoice == "judge" ? 1.18f : 1) * (State.players[a.owner].weapons ? 1.2f : 1) * (a.buffTimer > 0 ? d.buffDamage : 1);
        }

        public float Armor(Actor a)
        {
            return Def(a).armor + (a.pathChoice == "warden" ? 3 : 0) + (a.buffTimer > 0 ? Def(a).buffArmor : 0);
        }

        void Attack(Actor a, Actor target)
        {
            var d = Def(a);
            a.attackTimer = d.cooldown;
            float damage = Damage(a);
            float bonus = 1;
            foreach (var b in d.bonuses)
                if (Array.IndexOf(Def(target).tags, b.tag) >= 0)
                    bonus = Math.Max(bonus, b.multiplier);
            Hit(a, target, damage * bonus);
            Events.Add(new BattleEvent(d.range > 4 ? "projectile" : "hit", a.pos, target.pos, a.owner));
            if (d.aoe > 0)
                foreach (var e in State.actors.ToArray())
                    if (e.id != target.id && e.Alive && e.owner != a.owner && Point.Distance(e.pos, target.pos) <= d.aoe)
                        Hit(a, e, damage * .5f);
            if (d.firstHit)
                a.buffTimer = 0;
        }

        public void Hit(Actor attacker, Actor target, float damage)
        {
            if (!target.Alive || attacker.owner == target.owner)
                return;
            target.hp -= Math.Max(1, damage - Armor(target));
            if (target.hp > 0)
                return;
            target.hp = 0;
            Events.Add(new BattleEvent("death", target.pos, target.pos, target.owner));
            if (!Def(target).building)
                foreach (var h in State.actors)
                    if (h.Alive && h.owner == attacker.owner && Def(h).hero && (h.id == attacker.id || Point.Distance(h.pos, target.pos) <= 22))
                        AwardXp(h, Math.Max(1, Def(target).supply));
            if (Def(target).building)
                Nav.Rebuild(State.actors, Data);
        }

        public void AwardXp(Actor h, int amount)
        {
            if (!h.Alive || !Def(h).hero || h.level >= 5 || amount <= 0)
                return;
            h.xp += amount;
            while (h.level < 5 && h.xp >= XpThresholds[h.level])
            {
                float hp = MaxHp(h);
                h.level++;
                h.hp += MaxHp(h) - hp;
                Events.Add(new BattleEvent("rank", h.pos, h.pos, h.owner));
            }
        }

        Actor FindEnemy(Actor a, float range)
        {
            Query(a.pos, range + 8, nearby);
            Actor best = null;
            float score = float.MaxValue;
            foreach (var b in nearby)
                if (b.Alive && b.owner != a.owner && (a.owner != 0 || VisibleAt(b.pos)))
                {
                    float distance = Point.Distance(a.pos, b.pos) - Def(b).radius;
                    if (distance > range)
                        continue;
                    float value = distance + (Def(b).building ? 15 : 0) + (Def(b).worker ? 4 : 0) + b.hp / MaxHp(b) * 2;
                    if (value < score)
                    {
                        score = value;
                        best = b;
                    }
                }

            return best;
        }

        void RebuildSpatial()
        {
            foreach (var list in spatial.Values)
                list.Clear();
            foreach (var a in State.actors)
                if (a.Alive)
                {
                    int key = (int)(a.pos.z / 8) * 16 + (int)(a.pos.x / 8);
                    List<Actor> list;
                    if (!spatial.TryGetValue(key, out list))
                    {
                        list = new List<Actor>();
                        spatial[key] = list;
                    }

                    list.Add(a);
                }
        }

        void Query(Point pos, float radius, List<Actor> output)
        {
            output.Clear();
            int x0 = Math.Max(0, (int)((pos.x - radius) / 8)), x1 = Math.Min(15, (int)((pos.x + radius) / 8)), z0 = Math.Max(0, (int)((pos.z - radius) / 8)), z1 = Math.Min(15, (int)((pos.z + radius) / 8));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    List<Actor> list;
                    if (spatial.TryGetValue(z * 16 + x, out list))
                        output.AddRange(list);
                }
        }

        public void UpdateFog()
        {
            Array.Clear(Visible, 0, Visible.Length);
            foreach (var a in State.actors)
                if (a.Alive && a.owner == 0)
                {
                    float radius = Def(a).sight;
                    int cell = Navigation.Index(a.pos), cx = cell % 64, cz = cell / 64, r = (int)(radius / 2) + 1;
                    for (int z = Math.Max(0, cz - r); z <= Math.Min(63, cz + r); z++)
                        for (int x = Math.Max(0, cx - r); x <= Math.Min(63, cx + r); x++)
                            if (Point.Distance(a.pos, Navigation.Center(z * 64 + x)) <= radius)
                            {
                                Visible[z * 64 + x] = true;
                                State.explored[z * 64 + x] = true;
                            }
                }
        }

        void UpdateAi()
        {
            var home = Home(1);
            if (home == null)
                return;
            var workers = State.actors.FindAll(a => a.Alive && a.owner == 1 && Def(a).worker);
            for (int i = 0; i < workers.Count; i++)
                if (workers[i].order == Order.Idle)
                {
                    int type = i % 3;
                    ResourceNode best = null;
                    float distance = float.MaxValue;
                    foreach (var n in State.nodes)
                        if (n.type == type && n.amount > 0)
                        {
                            float d = Point.Distance(n.pos, workers[i].pos);
                            if (d < distance)
                            {
                                distance = d;
                                best = n;
                            }
                        }

                    if (best != null)
                        Issue(1, workers[i].id, Order.Gather, best.pos, best.id);
                }

            if (workers.Count < 8 && home.queue.Count < 1)
                Train(1, home.id, "thrall");
            string structure = null;
            if (!Has(1, "war_lodge"))
                structure = "war_lodge";
            else if (Capacity(1) - Supply(1) < 4)
                structure = "bone_pit";
            if (structure != null && !State.actors.Exists(a => a.Alive && a.owner == 1 && !a.complete) && workers.Count > 0)
            {
                for (int r = 12; r <= 26; r += 7)
                {
                    bool built = false;
                    for (int k = 0; k < 8; k++)
                    {
                        double angle = k * Math.PI / 4;
                        Point p = home.pos + new Point((float)Math.Cos(angle) * r, (float)Math.Sin(angle) * r);
                        Point snapped;
                        if (CanPlace(1, structure, p, out snapped) && Build(1, workers[0].id, structure, p) != null)
                        {
                            built = true;
                            break;
                        }
                    }

                    if (built)
                        break;
                }
            }

            foreach (var b in State.actors.ToArray())
                if (b.Alive && b.owner == 1 && b.complete && b.key == "war_lodge" && b.queue.Count < 2)
                    Train(1, b.id, "raider");
            var soldiers = State.actors.FindAll(a => a.Alive && a.owner == 1 && !Def(a).building && !Def(a).worker);
            var threat = State.actors.Find(a => a.Alive && a.owner == 0 && Point.Distance(a.pos, home.pos) < 25);
            if (threat != null)
                foreach (var s in soldiers)
                    Issue(1, s.id, Order.Attack, threat.pos, threat.id);
            else if (State.waveTimer <= 0 && soldiers.Count >= 5 && Home(0) != null)
            {
                foreach (var s in soldiers)
                    Issue(1, s.id, Order.AttackMove, Home(0).pos);
                State.waveTimer = 55;
            }

            foreach (var s in soldiers)
                if (s.abilityTimer <= 0 && FindEnemy(s, 5) != null)
                    Cast(1, s.id);
            if (State.players[1].riteTimer <= 0)
                Rite(1);
        }
    }
}
