using System;
using System.Collections.Generic;
using UnityEngine;

namespace PulseRush
{
    public sealed class ObstacleSpawner : MonoBehaviour
    {
        const int PoolSize = 12;
        [Header("Reproducible patterns")]
        [SerializeField] bool useFixedSeed;
        [SerializeField] int fixedSeed = 1701;
        [SerializeField] PatternDefinition[] patterns;
        [SerializeField] ObstacleController obstaclePrefab;
        readonly Stack<ObstacleController> pool = new Stack<ObstacleController>(PoolSize);
        readonly List<ObstacleController> active = new List<ObstacleController>(PoolSize);
        DifficultyManager difficulty;
        PlayerController player;
        PatternPlanner planner;
        System.Random random;
        float nextX;
        Sector sector;int beatIndex;
        bool passageCourse;
        bool ownsPatterns, lessonMode;
        Action collectCallback;
        Action<bool> pickupHandler;
        ObstacleController workingChain;
        public event Action<Vector2> Pickup;
        public event Action<SignalContact> Contact;
        public event Action<RouteSelection> RouteChoice;
        readonly List<RouteSelection> pendingRoutes=new List<RouteSelection>(2);
        readonly List<PendingPickup> pendingPickups = new List<PendingPickup>(12);
        readonly List<SignalContact> pendingContacts = new List<SignalContact>(4);
        readonly struct PendingPickup
        {
            public readonly Vector2 Position;
            public readonly bool Bonus;
            public readonly float Time;
            public PendingPickup(ObstacleController chain) { Position = chain.LastPickup; Bonus = chain.LastPickupBonus; Time = chain.LastPickupTime; }
        }
        public BarrierKind ImpactKind { get; private set; }
        public bool BonusPickup { get; private set; }
        public Vector2 ImpactPoint { get; private set; }
        public float ImpactTime { get; private set; } = 1;
        public float LastTravel { get; private set; }
        public float NextChoiceDistance
        {
            get { float d=float.PositiveInfinity;foreach(var c in active) if(c.Kind==BarrierKind.RouteSwitch&&c.X+c.Plan.Length*RouteRules.Selector>player.X) d=Mathf.Min(d,c.X+c.Plan.Length*RouteRules.Selector-player.X);return d; }
        }
        public double DistanceMeters { get; private set; }
        float lessonLeft, lessonRight;

        public void Setup(DifficultyManager settings, PlayerController controller)
        {
            difficulty = settings;
            player = controller;
            if (patterns == null || patterns.Length == 0) patterns = Resources.LoadAll<PatternDefinition>("Patterns");
            if (patterns.Length == 0) { patterns = PatternCatalog.CreateDefaults(); ownsPatterns = true; }
            Array.Sort(patterns, (a, b) => string.CompareOrdinal(a.patternId, b.patternId));
            if (!obstaclePrefab) obstaclePrefab = Resources.Load<ObstacleController>("Prefabs/ObstacleGroup");
            pickupHandler = HandlePickup;
            for (int i = 0; i < PoolSize; i++)
            {
                var chain = obstaclePrefab ? Instantiate(obstaclePrefab, transform) :
                    new GameObject("Chain " + (i + 1)).AddComponent<ObstacleController>();
                chain.transform.SetParent(transform, false);
                chain.Prepare();
                chain.Contact += QueueContact;
                chain.RouteChoice += QueueRoute;
                chain.gameObject.SetActive(false);
                pool.Push(chain);
            }


        }

        public void Clear()
        {
            foreach (var chain in active) Release(chain);
            active.Clear();
        }

        public void ResetCourse(float right, float seconds, float safeLeadSeconds, int seed, double distanceMeters = 0, Sector sector = Sector.Endless)
        {
            Clear();
            this.sector=sector;beatIndex=0;
            DistanceMeters = distanceMeters;
            RoadArt.SetTravel(distanceMeters);
            LastTravel = 0;
            lessonMode = false;
            difficulty.ConfigureSector(sector);
            difficulty.ConfigureViewport(right - player.X, player.Speed);
            int runSeed = useFixedSeed ? fixedSeed : seed;
            random = new System.Random(runSeed);
            var library = sector == Sector.Endless ? patterns : Array.FindAll(patterns, p => Sectors.Allows(sector, p.kind));
            planner = new PatternPlanner(library, runSeed, player.Y, sector != Sector.Endless);
            passageCourse = patterns[0].kind >= BarrierKind.Choke;
            safeLeadSeconds = Mathf.Max(safeLeadSeconds, difficulty.ReactionReserve);
            float lead = difficulty.SpeedLimit * safeLeadSeconds + PlayerController.HalfWidth + .35f;
            nextX = Mathf.Max(right + .55f, player.X + lead);
            if (passageCourse)
            {
                float origin = -right - 1;
                float firstNode = player.X + difficulty.Speed((float)DistanceMeters) * safeLeadSeconds - origin;
                float length = firstNode + 3.6f;
                var opening = planner.Opening(origin, length, firstNode);
                var chain = pool.Pop();
                chain.Spawn(opening, 0, seconds, player.X, difficulty.Speed((float)DistanceMeters), right);
                active.Add(chain);
                nextX = opening.Origin + opening.Length;
            }
            Fill(right, seconds);
        }

        public void BeginLesson(float left = float.NaN, float right = float.NaN)
        {
            if (!float.IsNaN(left)) lessonLeft = left;
            if (!float.IsNaN(right)) lessonRight = right;
            if (lessonRight <= 0) { lessonRight = Mathf.Max(2.16f, -player.X / .4f); lessonLeft = -lessonRight; }
            Clear();
            lessonMode = true;
            passageCourse = true;
            var chain = pool.Pop();
            float origin = lessonLeft - 1;
            float firstNode = player.X + 2.8f - origin;
            float length = Mathf.Max(lessonRight - origin + 4, firstNode + 6);
            var plan = new PatternPlan(patterns[0], 1, origin, 0, 0, Vector3.zero,
                0, 0, length, 4, 0, 3.65f, 3.65f, 0, firstNode, 1.45f, opening: true);
            chain.Spawn(plan, 0, 0, player.X, 1.9f, lessonRight);
            active.Add(chain);
        }

        public bool Step(float dt, float seconds, float left, float right, float beforeY, bool protectedNow, Action collect)
        {
            collectCallback = collect;
            pendingPickups.Clear(); pendingContacts.Clear();pendingRoutes.Clear();
            float distance = (lessonMode ? 1.9f : difficulty.Speed((float)DistanceMeters)) * dt;
            LastTravel = 0;
            nextX -= distance;
            if (!lessonMode) planner.Scroll(distance);
            var pilot = new Vector2(player.X, player.Y);
            var previousPilot = new Vector2(player.X, beforeY);
            bool hit = false;
            ImpactTime = 1;
            foreach (var chain in active)
            {
                workingChain = chain;
                if (chain.Step(distance, seconds, previousPilot, pilot, protectedNow, false,
                    Vector2.zero, Vector2.zero, pickupHandler, out _))
                {
                    hit = true;
                    if (chain.ImpactTime <= ImpactTime) ImpactKind = chain.Kind;
                    ImpactTime = Mathf.Min(ImpactTime, chain.ImpactTime);
                }
            }

            foreach (var pickup in pendingPickups)
            {
                if (hit && pickup.Time >= ImpactTime) continue;
                BonusPickup = pickup.Bonus;
                Pickup?.Invoke(pickup.Position);
                collectCallback();
            }
            foreach (var contact in pendingContacts) if (!hit || contact.Time < ImpactTime) Contact?.Invoke(contact);
            foreach(var route in pendingRoutes)if(!hit||route.Time<ImpactTime)RouteChoice?.Invoke(route);
            if (hit)
            {
                LastTravel = distance * ImpactTime;
                if (!lessonMode) DistanceMeters += LastTravel * RunProgress.MetersPerUnit;
                ImpactPoint = Vector2.Lerp(previousPilot, pilot, ImpactTime);
                foreach (var chain in active) chain.FreezeAt(ImpactTime, distance);
                RoadArt.SetTravel(DistanceMeters);
                return true;
            }
            LastTravel = distance;
            if (!lessonMode) DistanceMeters += distance * RunProgress.MetersPerUnit;
            RoadArt.SetTravel(DistanceMeters);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var chain = active[i];
                if (chain.End >= left - .6f) continue;
                active.RemoveAt(i);
                Release(chain);
            }
            if (!lessonMode) Fill(right, seconds);
            else if (active.Count == 0) BeginLesson();
            return false;
        }

        void HandlePickup(bool completedGroup)
        {
            pendingPickups.Add(new PendingPickup(workingChain));
        }
        void QueueContact(SignalContact contact) => pendingContacts.Add(contact);
        void QueueRoute(RouteSelection route)=>pendingRoutes.Add(route);

        void Fill(float right, float seconds)
        {
            while ((active.Count == 0 || nextX < right + 2.5f) && pool.Count > 0)
            {
                float arrivalDistance = (float)(DistanceMeters + Mathf.Max(0, nextX - player.X) * RunProgress.MetersPerUnit);
                var plan = Sectors.Authored(sector) ? RoadCourses.Plan(sector,beatIndex++,patterns,nextX,seconds,difficulty.SpeedLimit) :
                    planner.Next(nextX, seconds, difficulty.SpeedLimit, player.Speed,
                    difficulty.ReactionReserve, difficulty.InteractionSeconds(arrivalDistance), arrivalDistance);
                var chain = pool.Pop();
                chain.Spawn(plan, (float)random.NextDouble(), seconds, player.X, difficulty.Speed((float)DistanceMeters), right);
                active.Add(chain);
                nextX = plan.IsPassage ? plan.Origin + plan.Length :
                    plan.Origin + Mathf.Max(plan.Interval * difficulty.Speed(seconds), plan.EndOffset + 1.05f);
            }
        }

        void Release(ObstacleController chain)
        {
            chain.gameObject.SetActive(false);
            pool.Push(chain);
        }

        void OnDestroy()
        {
            if (!ownsPatterns) return;
            foreach (var item in patterns) Destroy(item);
        }
    }
}
