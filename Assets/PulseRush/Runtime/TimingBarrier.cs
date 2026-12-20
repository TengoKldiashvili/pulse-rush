using UnityEngine;

namespace PulseRush
{
    // Keep legacy numeric values for existing serialized content.
    public enum BarrierKind { Block, Scanner, Arm, Fork, MovingBlock, Corridor, PulseGate,
        Choke, WaveTunnel, SlidingGap, BreathingWalls, AlternatingTeeth,
        EnergyIsland, EnergyFront, CrimsonComet, CompressionWave, DoubleLock, SlantedFins, SplitRoute, RouteSwitch }

    sealed class TimingBarrier
    {
        const float ScannerHalfHeight = 2.70f;
        const float ScannerHalfWidth = .14f;
        const float ArmHalfLength = 1.30f;
        const float ArmHalfWidth = .12f;
        static readonly Color Amber = new Color32(255, 179, 76, 255);
        static readonly Color Orange = new Color32(255, 91, 54, 255);

        readonly Transform root;
        readonly Transform scanner, arm, armOutline;
        readonly SpriteRenderer laserGlow, laserCore;
        BarrierKind kind;
        float center, phase, spin, angle, previousAngle;
        float warningDuration = .8f, activeDuration = .48f, speed = 3.4f;
        float warningStarted = -1;
        bool scannerLive, previousScannerLive;

        public TimingBarrier(Transform parent)
        {
            root = Child("Timing barrier", parent);
            scanner = Child("Laser scanner", root);
            laserGlow = PulseArt.Tile(scanner, Amber, 2, "Glow");
            laserCore = PulseArt.Tile(scanner, Amber, 3, "Beam");
            for (int side = -1; side <= 1; side += 2)
            {
                var emitter = PulseArt.Tile(scanner, Orange, 3, "Emitter " + side);
                float emitterY = side * (ScannerHalfHeight - .14f);
                PulseArt.Box(emitter, 0, emitterY, .39f, .26f);
                var warning = PulseArt.Tile(scanner, Amber, 2, "Warning " + side);
                PulseArt.Box(warning, -.36f, emitterY, .36f, .054f);
            }

            armOutline = Child("Arm sweep preview", root);
            for (int segment = 0; segment < 12; segment++)
            {
                float degrees = segment * 30;
                float radians = degrees * Mathf.Deg2Rad;
                var mark = PulseArt.Tile(armOutline, new Color32(255, 163, 81, 75), 1, "Arc " + segment);
                PulseArt.Box(mark, ArmHalfLength * Mathf.Cos(radians), ArmHalfLength * Mathf.Sin(radians), .27f, .028f);
                mark.transform.localRotation = Quaternion.Euler(0, 0, degrees + 90);
            }

            arm = Child("Rotating arm", root);
            var edge = PulseArt.Tile(arm, Orange, 2, "Edge");
            var core = PulseArt.Tile(arm, Amber, 3, "Core");
            var pivot = PulseArt.Tile(arm, new Color32(255, 227, 177, 255), 4, "Pivot");
            PulseArt.Box(edge, 0, 0, ArmHalfLength * 2, ArmHalfWidth * 2);
            PulseArt.Box(core, 0, 0, ArmHalfLength * 1.87f, .075f);
            PulseArt.Box(pivot, 0, 0, .29f, .29f);
        }

        public static float Center(BarrierKind kind, float side) => side * (kind == BarrierKind.Scanner ? 2.20f : 1.05f);
        public static float LeadingEdge(BarrierKind kind) => kind == BarrierKind.Arm ? ArmHalfLength : .54f;

        public void Configure(PatternDefinition definition, float scrollSpeed)
        {
            warningDuration = definition.laserWarningSeconds;
            activeDuration = definition.laserActiveSeconds;
            spin = definition.armDegreesPerSecond;
            speed = scrollSpeed;
        }

        public void Reset(BarrierKind pattern, float y, float seed, float seconds, float distanceAhead)
        {
            kind = pattern;
            center = y;
            phase = seed * 360;
            spin = (seed < .5f ? 1 : -1) * Mathf.Abs(spin == 0 ? 95 : spin);
            scanner.gameObject.SetActive(kind == BarrierKind.Scanner);
            arm.gameObject.SetActive(kind == BarrierKind.Arm);
            armOutline.gameObject.SetActive(kind == BarrierKind.Arm);
            root.gameObject.SetActive(kind == BarrierKind.Scanner || kind == BarrierKind.Arm);
            root.localPosition = new Vector3(ObstacleController.BarrierOffset, center);
            warningStarted = -1;
            if (kind == BarrierKind.Scanner) PaintScanner(false);
            Update(seconds, distanceAhead);
            previousScannerLive = scannerLive;
            previousAngle = angle;
        }

        public void Update(float seconds, float distanceAhead)
        {
            previousScannerLive = scannerLive;
            previousAngle = angle;
            if (kind == BarrierKind.Arm)
            {
                angle = seconds * spin + phase;
                arm.localRotation = Quaternion.Euler(0, 0, angle);
            }
            else if (kind == BarrierKind.Scanner)
            {
                if (warningStarted < 0 && distanceAhead <= speed * (warningDuration + activeDuration * .5f + .1f))
                    warningStarted = seconds;
                float elapsed = warningStarted < 0 ? -1 : seconds - warningStarted;
                bool live = elapsed >= warningDuration && elapsed < warningDuration + activeDuration;
                if (scannerLive != live) PaintScanner(live);
                if (!live)
                {
                    float progress = elapsed < 0 ? 0 : Mathf.Clamp01(elapsed / warningDuration);
                    float alpha = elapsed >= warningDuration + activeDuration ? .13f : Mathf.Lerp(.20f, .85f, progress);
                    laserCore.color = new Color(1, .68f, .24f, alpha);
                }
            }
        }

        void PaintScanner(bool live)
        {
            scannerLive = live;
            laserGlow.color = live ? new Color32(255, 64, 31, 100) : new Color32(255, 171, 61, 42);
            laserCore.color = live ? new Color32(255, 218, 150, 255) : Amber;
            PulseArt.Box(laserGlow, 0, 0, live ? ScannerHalfWidth * 2 : .12f, ScannerHalfHeight * 2);
            PulseArt.Box(laserCore, 0, 0, live ? .085f : .035f, ScannerHalfHeight * 2);
        }

        public bool Hit(Vector2 from, Vector2 to, float oldX, float x, float halfWidth, float halfHeight)
        {
            from -= new Vector2(oldX + ObstacleController.BarrierOffset, center);
            to -= new Vector2(x + ObstacleController.BarrierOffset, center);
            if (kind == BarrierKind.Scanner)
            {
                if (!scannerLive && !previousScannerLive) return false;
                return ObstacleMath.SweptBox(from, to, -ScannerHalfWidth - halfWidth, ScannerHalfWidth + halfWidth,
                    -ScannerHalfHeight - halfHeight, ScannerHalfHeight + halfHeight);
            }

            if (kind != BarrierKind.Arm) return false;
            float radius = ArmHalfLength + ArmHalfWidth + Mathf.Max(halfWidth, halfHeight);
            if (Mathf.Min(Mathf.Abs(from.x), Mathf.Abs(to.x)) > radius && from.x * to.x > 0) return false;
            return ObstacleMath.SweptRotatingBox(from, to, previousAngle, angle, ArmHalfLength, ArmHalfWidth, halfWidth, halfHeight);
        }

        static Transform Child(string name, Transform parent) => PulseArt.Child(parent, name);
    }
}
