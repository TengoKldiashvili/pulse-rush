using System;
using System.Collections.Generic;

namespace PulseRush
{
    public enum CircuitKind { Link, Cut, Diode, Relay, Sequence, OuterLoop }
    public enum CircuitEvent { None, Moved, Backtrack, Rejected, Delivered, Overload, Failed, BoardChanged, LessonChanged, LessonFinished }

    // A contract is immutable once visible. The same directed graph drives drawing, input and the solver.
    public sealed class CircuitContract
    {
        public readonly int Start, Goal;
        public readonly CircuitKind Kind;
        public readonly ulong Connections;
        readonly int[] relays;
        readonly int[] solution;
        public int RelayCount => relays.Length;
        public int MinimumHops => solution.Length - 1;
        public int Relay(int index) => relays[index];
        public int SolutionNode(int index) => solution[index];
        public int SolutionLength => solution.Length;

        public CircuitContract(int start, int goal, CircuitKind kind, ulong connections, params int[] via)
        {
            Start = start; Goal = goal; Kind = kind; Connections = connections;
            relays = (int[])via.Clone();
            solution = CircuitRules.Solve(this);
            if (solution.Length < 2) throw new ArgumentException("A circuit must have a traversable route.");
        }

        public bool Allows(int from, int to) => from >= 0 && from < 7 && to >= 0 && to < 7 &&
            (Connections & CircuitRules.Bit(from, to)) != 0;
    }

    public static class CircuitRules
    {
        public const int Contacts = 7, Core = 6;
        public const double MetersPerLink = 20;
        public static ulong Bit(int from, int to) => 1UL << (from * Contacts + to);
        public static bool Neighbors(int a, int b) => a != b && a >= 0 && b >= 0 && a < 7 && b < 7 &&
            (a == Core || b == Core || (a + 1) % 6 == b || (b + 1) % 6 == a);
        public static ulong FullGraph
        {
            get
            {
                ulong mask = 0;
                for (int a = 0; a < 7; a++) for (int b = 0; b < 7; b++)
                    if (Neighbors(a, b)) mask |= Bit(a, b);
                return mask;
            }
        }

        public static int AdvanceRelay(CircuitContract contract, int node, int phase) =>
            phase < contract.RelayCount && node == contract.Relay(phase) ? phase + 1 : phase;

        // Breadth-first search includes relay progress; visiting the right contact in the wrong order does not count.
        public static int[] Solve(CircuitContract contract)
        {
            int states = Contacts * (contract.RelayCount + 1);
            var previous = new int[states];
            for (int i = 0; i < states; i++) previous[i] = -2;
            int first = contract.Start;
            previous[first] = -1;
            var queue = new Queue<int>(); queue.Enqueue(first);
            while (queue.Count > 0)
            {
                int state = queue.Dequeue(), node = state % Contacts, phase = state / Contacts;
                if (node == contract.Goal && phase == contract.RelayCount)
                {
                    var result = new List<int>();
                    while (state >= 0) { result.Add(state % Contacts); state = previous[state]; }
                    result.Reverse(); return result.ToArray();
                }
                for (int next = 0; next < Contacts; next++)
                {
                    if (!contract.Allows(node, next)) continue;
                    int nextPhase = AdvanceRelay(contract, next, phase);
                    int nextState = nextPhase * Contacts + next;
                    if (previous[nextState] != -2) continue;
                    previous[nextState] = state; queue.Enqueue(nextState);
                }
            }
            return Array.Empty<int>();
        }

        public static float Duration(int delivered, int hops, bool recovery) =>
            Math.Max(1.7f, 5.8f - delivered * .075f) + hops * .34f + (recovery ? 1.1f : 0);

        public static CircuitKind KindFor(int index, Random random)
        {
            if (index < 2) return CircuitKind.Link;
            if (index < 5) return CircuitKind.Cut;
            if (index == 5) return CircuitKind.Relay;
            if (index == 6) return CircuitKind.Diode;
            if (index == 7) return CircuitKind.OuterLoop;
            if (index < 12) return (CircuitKind)(1 + index % 3);
            if (index == 12) return CircuitKind.Sequence;
            if (index % 7 == 6) return CircuitKind.Cut;
            return (CircuitKind)(1 + random.Next(5));
        }

        public static CircuitContract Generate(Random random, int index, int start)
        {
            CircuitKind kind = KindFor(index, random);
            if (kind == CircuitKind.OuterLoop && start == Core) kind = CircuitKind.Relay;
            int length = kind == CircuitKind.Sequence ? 5 : kind == CircuitKind.OuterLoop ? 3 :
                index < 2 ? 2 : Math.Min(5, 2 + index / 14 + random.Next(2));
            // Build a valid, simple route first, then place restrictions around it.
            var route = new List<int> { start };
            int visited = 1 << start;
            for (int hop = 0; hop < length; hop++)
            {
                var choices = new List<int>();
                for (int next = 0; next < 7; next++)
                    if (Neighbors(route[route.Count - 1], next) && (visited & (1 << next)) == 0 &&
                        (kind != CircuitKind.OuterLoop || next != Core)) choices.Add(next);
                if (choices.Count == 0) break;
                int selected = choices[random.Next(choices.Count)];
                route.Add(selected); visited |= 1 << selected;
            }
            ulong protectedLinks = 0;
            for (int hop = 1; hop < route.Count; hop++) protectedLinks |= Bit(route[hop - 1], route[hop]);
            ulong graph = FullGraph;
            for (int a = 0; a < 7; a++) for (int b = a + 1; b < 7; b++)
            {
                if (!Neighbors(a, b)) continue;
                bool forward = (protectedLinks & Bit(a, b)) != 0, reverse = (protectedLinks & Bit(b, a)) != 0;
                bool outside = kind == CircuitKind.OuterLoop && (a == Core || b == Core);
                bool cut = kind != CircuitKind.Link && !forward && !reverse && random.NextDouble() < (index < 14 ? .24 : .47);
                if (outside || cut) graph &= ~(Bit(a, b) | Bit(b, a));
                else if (kind == CircuitKind.Diode || (index > 25 && kind == CircuitKind.Sequence))
                {
                    if (forward) graph &= ~Bit(b, a);
                    else if (reverse) graph &= ~Bit(a, b);
                    else if (random.NextDouble() < .55) graph &= ~(random.Next(2) == 0 ? Bit(a, b) : Bit(b, a));
                }
            }
            if (kind == CircuitKind.Cut && graph == FullGraph)
            {
                bool removed = false;
                for (int a = 0; a < 7 && !removed; a++) for (int b = a + 1; b < 7 && !removed; b++)
                    if (Neighbors(a, b) && (protectedLinks & (Bit(a, b) | Bit(b, a))) == 0)
                    { graph &= ~(Bit(a, b) | Bit(b, a)); removed = true; }
            }
            int[] relays = kind == CircuitKind.Sequence ? new[] { route[1], route[route.Count - 2] } :
                kind == CircuitKind.Relay ? new[] { route[route.Count / 2] } : Array.Empty<int>();
            return new CircuitContract(start, route[route.Count - 1], kind, graph, relays);
        }

        public static CircuitContract Lesson(int stage)
        {
            ulong graph = FullGraph;
            if (stage == 1) return new CircuitContract(Core, 0, CircuitKind.Link, graph);
            if (stage == 2)
            {
                graph &= ~(Bit(0, 1) | Bit(1, 0) | Bit(0, 5) | Bit(5, 0));
                return new CircuitContract(0, 2, CircuitKind.Cut, graph);
            }
            return new CircuitContract(2, 4, CircuitKind.Relay, graph, 0);
        }
    }

    public sealed class CircuitSession
    {
        readonly int[] path = new int[64];
        Random random;
        bool delivered;
        public CircuitContract Contract { get; private set; }
        public CircuitContract Preview { get; private set; }
        public int Head => path[PathCount - 1];
        public int PathCount { get; private set; }
        public int Moves { get; private set; }
        public int RelayProgress { get; private set; }
        public int Completed { get; private set; }
        public int Integrity { get; private set; }
        public int Lesson { get; private set; }
        public int LastEnergy { get; private set; }
        public float Duration { get; private set; }
        public float Remaining { get; private set; }
        public float Settling { get; private set; }
        public bool Delivered => delivered;
        public bool Dead => Integrity <= 0;
        public bool Recovery => Completed >= 13 && Completed % 7 == 6;
        public int PathNode(int index) => path[index];

        public void Begin(int seed, bool lesson)
        {
            random = new Random(seed); Completed = LastEnergy = 0; Integrity = 3; Lesson = lesson ? 1 : 0;
            Load(lesson ? CircuitRules.Lesson(1) : CircuitRules.Generate(random, 0, CircuitRules.Core));
            Preview = lesson ? CircuitRules.Lesson(2) : CircuitRules.Generate(random, 1, Contract.Goal);
        }

        void Load(CircuitContract contract)
        {
            Contract = contract; PathCount = 1; Moves = 0; path[0] = contract.Start; RelayProgress = 0;
            Duration = CircuitRules.Duration(Completed, contract.MinimumHops, Recovery);
            Remaining = Duration; Settling = 0; delivered = false;
        }

        public CircuitEvent Select(int node)
        {
            if (Contract == null || Dead || Settling > 0 || node == Head) return CircuitEvent.None;
            // Revisiting a contact retains relay progress; the input graph matches the solver exactly.
            if (!Contract.Allows(Head, node)) return CircuitEvent.Rejected;
            if (PathCount == path.Length) { Array.Copy(path, 1, path, 0, path.Length - 1); PathCount--; }
            path[PathCount++] = node;
            if (Moves < int.MaxValue) Moves++;
            RelayProgress = CircuitRules.AdvanceRelay(Contract, node, RelayProgress);
            if (node != Contract.Goal || RelayProgress < Contract.RelayCount) return CircuitEvent.Moved;
            delivered = true;
            LastEnergy = 1 + (Moves == Contract.MinimumHops ? 1 : 0) + (Remaining >= Duration * .4f ? 1 : 0);
            Settling = .38f;
            return CircuitEvent.Delivered;
        }

        public CircuitEvent Tick(float seconds)
        {
            if (Contract == null || Dead || seconds <= 0 || float.IsNaN(seconds) || float.IsInfinity(seconds)) return CircuitEvent.None;
            if (Settling > 0)
            {
                Settling = Math.Max(0, Settling - seconds);
                if (Settling > 0) return CircuitEvent.None;
                if (!delivered) { Load(Contract); return CircuitEvent.BoardChanged; }
                if (Lesson > 0)
                {
                    Lesson++;
                    if (Lesson <= 3)
                    {
                        Load(CircuitRules.Lesson(Lesson));
                        Preview = Lesson < 3 ? CircuitRules.Lesson(Lesson + 1) : null;
                        return CircuitEvent.LessonChanged;
                    }
                    Lesson = 0; Completed = 0;
                    Load(CircuitRules.Generate(random, 0, CircuitRules.Core));
                    Preview = CircuitRules.Generate(random, 1, Contract.Goal);
                    return CircuitEvent.LessonFinished;
                }
                Completed++;
                Load(Preview);
                Preview = CircuitRules.Generate(random, Completed + 1, Contract.Goal);
                return CircuitEvent.BoardChanged;
            }
            if (Lesson > 0) return CircuitEvent.None;
            Remaining = Math.Max(0, Remaining - seconds);
            if (Remaining > 0) return CircuitEvent.None;
            Integrity--; Settling = .85f; delivered = false;
            return Dead ? CircuitEvent.Failed : CircuitEvent.Overload;
        }

        public void Revive()
        {
            Integrity = 1; Load(Contract);
            // A rewarded return grants a full reading window, without changing the visible puzzle.
            Duration += 1.2f; Remaining = Duration;
        }
    }
}
