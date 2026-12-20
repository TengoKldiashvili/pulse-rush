using System;
using UnityEngine;

namespace PulseRush
{
    // A chain and its barrier share one pooled transform.
    public sealed class ObstacleController : MonoBehaviour
    {
        [SerializeField] PatternDefinition defaultPattern;
        public void SetDefaultPattern(PatternDefinition value) => defaultPattern = value;
        public const int NodeCount = 3;
        const int MaximumNodes = 6;
        public const float NodeSpacing = 1.45f;
        public const float BarrierOffset = 4.65f;
        public const float BarrierHalfWidth = .48f;
        public const float BarrierHalfHeight = .48f;
        const float ForkBarrierOffset = 1.16f;
        const float ForkFirstNode = 2.04f;
        const float ForkHalfHeight = .78f;
        const float PickupHalfSize = .31f;
        static readonly Color Solid = new Color32(255, 108, 63, 255);
        static readonly Color Breakable = new Color32(255, 162, 91, 255);
        readonly Transform[] nodes = new Transform[MaximumNodes];
        readonly float[] nodeY = new float[MaximumNodes];
        readonly SpriteRenderer[] nodeCores = new SpriteRenderer[MaximumNodes];
        readonly SpriteRenderer[] nodeEdges = new SpriteRenderer[MaximumNodes];
        readonly SpriteRenderer[] nodeHalos = new SpriteRenderer[MaximumNodes];
        TimingBarrier timing;
        PatternHazards patternHazards;
        PassageWalls passage;
        PassageFeatures features;
        ContactWindows contacts;
        public event Action<SignalContact> Contact;
        public event Action<RouteSelection> RouteChoice;
        public int SelectedRoute=>contacts.SelectedRoute;
        public float RouteSafeY(float offset,float seconds) => Kind==BarrierKind.RouteSwitch ? features.GateCenter(seconds)*CorridorGeometry.Platform(offset/Plan.Length,.25f,.55f,.80f,.98f) : Plan.SafeY(offset,seconds);
        public float LastPickupTime { get; private set; }
        float previousSeconds;
        PatternDefinition definition;
        public Vector2 LastPickup { get; private set; }
        public int ChainCount => collected;
        public bool LastPickupBonus { get; private set; }
        public int ActiveNodeCount => Kind == BarrierKind.SplitRoute || Kind == BarrierKind.RouteSwitch ? MaximumNodes : NodeCount;
        public bool NodeIsBonus(int index) => IsPassage && (Plan.BonusRoute || (Kind == BarrierKind.SplitRoute || Kind == BarrierKind.RouteSwitch) && index >= NodeCount);
        public bool DestroyedThisStep { get; private set; }
        public float ImpactTime { get; private set; } = 1;
        public PatternPlan Plan { get; private set; }
        float blockOffset, blockHalfHeight, nodeStart;
        Transform block;
        SpriteRenderer shell;
        GameObject stripes;
        float x, center, sway, phase, barrierY;
        bool breakable;
        int collected;

        public BarrierKind Kind { get; private set; }
        public float X => x;
        public float BarrierX => x + blockOffset;
        public float BarrierY => barrierY;
        public bool IsPassage => Kind >= BarrierKind.Choke;
        public bool HasBarrier => IsPassage || IsTimingBarrier || Kind == BarrierKind.Corridor || block.gameObject.activeSelf;
        public float BarrierHalfSpan => IsTimingBarrier ? TimingBarrier.LeadingEdge(Kind) : BarrierHalfWidth;
        public float End => IsPassage ? x + Plan.Length : Kind == BarrierKind.Corridor ? x + PatternPlanner.CorridorLength + .3f : x + Mathf.Max(blockOffset + BarrierHalfSpan, NodeOffset(NodeCount - 1) + PickupHalfSize);
        public float NodeY(int index) => nodeY[index];
        public float NodeWorldX(int index) => x + NodeOffset(index);
        bool IsTimingBarrier => Kind == BarrierKind.Scanner || Kind == BarrierKind.Arm;

        public void Prepare()
        {
            for (int i = 0; i < MaximumNodes; i++)
            {
                var node = nodes[i] = PulseArt.Child(transform, "Energy node " + i);
                var halo = nodeHalos[i] = PulseArt.Tile(node, PulseArt.Cyan, 1, "Halo");
                var edge = nodeEdges[i] = PulseArt.Tile(node, PulseArt.Cyan, 2, "Edge");
                var core = nodeCores[i] = PulseArt.Tile(node, PulseArt.Cyan, 3, "Core");
                halo.sprite = Resources.Load<Sprite>("Art/Glow");
                Diamond(halo, .72f);
                Diamond(edge, .33f);
                Diamond(core, .13f);
                halo.enabled=edge.enabled=core.enabled=false;
                var battery = new RoadMesh(node,"Machined energy cell");
                battery.Box(0,0,.34f,.30f,.10f,RoadArt.Steel);
                battery.Box(0,0,.22f,.15f,.13f,PulseArt.Cyan);
                battery.Box(.08f,0,.045f,.11f,.14f,PulseArt.Hot*.8f);
                battery.Apply();
                node.gameObject.AddComponent<RoadMeshOwner>().Mesh=battery;
            }

            block = PulseArt.Child(transform, "Barrier");
            shell = PulseArt.Tile(block, Solid, 2, "Edge");
            shell.sprite = Resources.Load<Sprite>("Art/Bevel");
            PulseArt.Box(shell, 0, 0, BarrierHalfWidth * 2, BarrierHalfHeight * 2);
            var inset = PulseArt.Tile(block, new Color32(46, 28, 26, 255), 3, "Inset");
            inset.sprite = Resources.Load<Sprite>("Art/Bevel");
            PulseArt.Box(inset, 0, 0, .74f, .70f);
            var rail = PulseArt.Tile(block, Solid, 4, "Rail");
            PulseArt.Box(rail, -.34f, 0, .07f, .7f);
            stripes = PulseArt.Child(block, "Pulse stripes").gameObject;
            for (int i = -1; i <= 1; i++)
            {
                var stripe = PulseArt.Tile(stripes.transform, new Color32(255, 214, 153, 255), 4, "Lock " + i);
                PulseArt.Box(stripe, i * .16f, 0, .07f, .39f);
                stripe.transform.localRotation = Quaternion.Euler(0, 0, -27);
            }
            timing = new TimingBarrier(transform);
            patternHazards = new PatternHazards(transform);
            var walls = PulseArt.Child(transform, "Continuous passage");
            passage = walls.GetComponent<PassageWalls>();
            if (!passage) passage = walls.gameObject.AddComponent<PassageWalls>();
            passage.Prepare();
            passage.gameObject.SetActive(false);
            features = PulseArt.Child(transform, "Passage features").gameObject.AddComponent<PassageFeatures>();
            features.gameObject.SetActive(false);
            contacts = new ContactWindows(transform);
            contacts.Route += value=>{features.SelectRoute(value.Side,value.Seconds);RouteChoice?.Invoke(value);};
            if (defaultPattern)
            {
                var preview = new PatternPlanner(new[] { defaultPattern }, 7, 0).Next(0, 120, 7, 10.5f, .34f, 2);
                Spawn(preview, 0, 0, -4, 3.4f);
            }
        }

        public void Spawn(PatternPlan plan, float phase, float seconds, float playerX, float speed, float right = float.NaN)
        {
            Plan = plan;
            previousSeconds = seconds;
            definition = plan.Definition;
            timing.Configure(definition, speed);
            Spawn(plan.Origin, plan.Nodes, plan.Center, plan.Amplitude, definition.destructible, phase, seconds, plan.Kind, playerX);
            patternHazards.Reset(plan, seconds);
            if (plan.IsPassage)
            {
                block.gameObject.SetActive(false);
                passage.Configure(plan, seconds);
                features.Configure(plan, seconds, playerX, speed, right);
                for (int i = 0; i < ActiveNodeCount; i++)
                {
                    nodes[i].localScale=Vector3.one*(NodeIsBonus(i)?1.25f:1);
                    Diamond(nodeEdges[i], NodeIsBonus(i) ? .41f : .33f);
                    Diamond(nodeHalos[i], NodeIsBonus(i) ? .95f : .72f);
                }
                UpdateNodes(seconds);
            }
            contacts.Configure(plan);
            if (Kind == BarrierKind.Corridor)
            {
                for (int i = 0; i < NodeCount; i++)
                {
                    nodeY[i] = plan.SafeY(NodeOffset(i));
                    nodes[i].localPosition = new Vector3(NodeOffset(i), nodeY[i]);
                }
            }
        }

        public void Spawn(float atX, Vector3 chain, float blockCenter, float amplitude, bool canBreak, float seed,
            float seconds, BarrierKind kind = BarrierKind.Block, float playerX = 0)
        {
            Kind = kind;
            if (!IsPassage) contacts.Hide();
            passage.gameObject.SetActive(false);
            features.gameObject.SetActive(false);
            x = atX;
            center = blockCenter;
            sway = amplitude;
            phase = seed * 2 * Mathf.PI;
            breakable = canBreak || kind == BarrierKind.Fork || kind == BarrierKind.PulseGate;
            nodeStart = kind == BarrierKind.Fork ? ForkFirstNode : 0;
            blockOffset = kind == BarrierKind.Fork ? ForkBarrierOffset : BarrierOffset;
            blockHalfHeight = kind == BarrierKind.Fork || kind == BarrierKind.PulseGate ? ForkHalfHeight : BarrierHalfHeight;
            collected = 0;
            for (int i = 0; i < MaximumNodes; i++)
            {
                nodeY[i] = chain[i % NodeCount];
                nodes[i].localPosition = new Vector3(NodeOffset(i), nodeY[i]);
                nodes[i].gameObject.SetActive(i < ActiveNodeCount);
            }

            SetNodesLocked(kind == BarrierKind.Fork);
            shell.color = kind == BarrierKind.PulseGate ? new Color32(255, 190, 110, 255) : breakable ? Breakable : Solid;
            for (int i = 0; i < stripes.transform.childCount; i++)
                stripes.transform.GetChild(i).GetComponent<SpriteRenderer>().color = kind == BarrierKind.PulseGate
                    ? PulseArt.Cyan : new Color32(255, 214, 153, 255);
            stripes.SetActive(breakable);
            block.localScale = new Vector3(1, blockHalfHeight / BarrierHalfHeight, 1);
            block.gameObject.SetActive(!IsTimingBarrier && kind != BarrierKind.Corridor && !IsPassage);
            patternHazards.Hide();
            timing.Reset(kind, center, seed, seconds, BarrierX - playerX);
            Move(seconds);
            gameObject.SetActive(true);
        }

        public bool Step(float distance, float seconds, Vector2 previousPilot, Vector2 pilot, bool shielded,
            bool pulseActive, Vector2 previousPulse, Vector2 pulse, Action<bool> collect, out bool pulseHit)
        {
            DestroyedThisStep = false;
            ImpactTime = 1;
            float oldX = x, oldY = barrierY;
            x -= distance;
            Move(seconds);
            if (IsTimingBarrier) timing.Update(seconds, BarrierX - pilot.x);
            patternHazards.Update(seconds);
            if (IsPassage)
            {
                passage.UpdateProfile(seconds, x);
                features.UpdateProfile(seconds, x);
                UpdateNodes(seconds);
            }

            pulseHit = pulseActive && HasBarrier && HitsBarrier(previousPulse, pulse, oldX, oldY, .21f, .36f);
            if (pulseHit && breakable)
            {
                block.gameObject.SetActive(false);
                DestroyedThisStep = true;
                if (Kind == BarrierKind.Fork) SetNodesLocked(false);
            }

            float contact = float.PositiveInfinity;
            if (!shielded)
            {
                if (patternHazards.Hit(previousPilot, pilot, oldX, x,
                    PlayerController.HalfWidth, PlayerController.HalfHeight)) contact = 1;
                if (IsPassage)
                {
                    if (passage.Sweep(previousPilot, pilot, oldX, x, out float wallAt)) contact = Mathf.Min(contact, wallAt);
                    if (features.Sweep(previousPilot, pilot, oldX, x, out float featureAt)) contact = Mathf.Min(contact, featureAt);
                }
                else if (HasBarrier && HitsBarrier(previousPilot, pilot, oldX, oldY,
                    PlayerController.HalfWidth, PlayerController.HalfHeight)) contact = 1;
            }
            bool hit = !float.IsPositiveInfinity(contact);
            ImpactTime = hit ? contact : 1;
            contacts.Step(oldX, x, previousPilot, pilot, seconds, seconds - previousSeconds,
                hit ? contact : float.PositiveInfinity, Contact);
            previousSeconds = seconds;
            if (Kind == BarrierKind.Fork && HasBarrier) return hit;

            var from = previousPilot - Vector2.right * oldX;
            var to = pilot - Vector2.right * x;
            const float reachX = PickupHalfSize + PlayerController.HalfWidth;
            const float reachY = PickupHalfSize + PlayerController.HalfHeight;
            for (int i = 0; i < ActiveNodeCount; i++)
            {
                if (!nodes[i].gameObject.activeSelf) continue;
                float at = NodeOffset(i);
                if (!ObstacleMath.SweptBoxTime(from, to, at - reachX, at + reachX, nodeY[i] - reachY, nodeY[i] + reachY,
                    out float pickupAt) || hit && pickupAt >= contact) continue;
                nodes[i].gameObject.SetActive(false);
                LastPickup = new Vector2(x + at, nodeY[i]);
                LastPickupTime = pickupAt;
                LastPickupBonus = NodeIsBonus(i);
                collect(++collected == ActiveNodeCount);
            }
            return hit;
        }

        public void FreezeAt(float t, float distance)
        {
            x += distance * (1 - t);
            transform.localPosition = new Vector3(x, 0);
            if (IsPassage)
            {
                passage.FreezeAt(t, x);
                features.FreezeAt(t, x);
            }
        }

        float NodeOffset(int index) => IsPassage ? Plan.NodeX(index % NodeCount) : nodeStart + index * NodeSpacing;

        void UpdateNodes(float seconds)
        {
            for (int i = 0; i < ActiveNodeCount; i++)
            {
                nodeY[i] = Plan.PickupY(i, seconds);
                nodes[i].localPosition = new Vector3(NodeOffset(i), nodeY[i]);
            }
        }

        public float Clearance(float worldX, float y) => IsPassage ?
            Mathf.Min(passage.Clearance(worldX, y), features.Clearance(worldX, y)) : float.PositiveInfinity;

        void SetNodesLocked(bool locked)
        {
            Color halo = locked ? new Color32(28, 37, 65, 28) : new Color32(0, 191, 255, 44);
            Color edge = locked ? new Color32(58, 119, 127, 255) : PulseArt.Cyan;
            Color core = locked ? PulseArt.Wall : PulseArt.Hot;
            for (int i = 0; i < MaximumNodes; i++)
            {
                nodeHalos[i].color = halo;
                nodeEdges[i].color = edge;
                nodeCores[i].color = core;
            }
        }

        bool HitsBarrier(Vector2 from, Vector2 to, float oldX, float oldY, float halfWidth, float halfHeight)
        {
            if (IsPassage || Kind == BarrierKind.Corridor) return false;
            if (IsTimingBarrier) return timing.Hit(from, to, oldX, x, halfWidth, halfHeight);
            from -= new Vector2(oldX + blockOffset, oldY);
            to -= new Vector2(BarrierX, barrierY);
            float reachX = BarrierHalfWidth + halfWidth;
            float reachY = blockHalfHeight + halfHeight + .003f;
            return ObstacleMath.SweptBox(from, to, -reachX, reachX, -reachY, reachY);
        }

        void Move(float seconds)
        {
            barrierY = center + sway * Mathf.Sin(seconds * (definition ? definition.motionFrequency : 2) + phase);
            transform.localPosition = new Vector3(x, 0);
            if (!IsTimingBarrier) block.localPosition = new Vector3(blockOffset, barrierY);
        }

        static void Diamond(SpriteRenderer sprite, float size)
        {
            PulseArt.Box(sprite, 0, 0, size, size);
            sprite.transform.localRotation = Quaternion.Euler(0, 0, 45);
        }
    }
}
