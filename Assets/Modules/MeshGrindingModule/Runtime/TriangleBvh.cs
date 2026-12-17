using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Game.MeshGrinding
{
    /// <summary>
    /// A tree of boxes over the triangles of a mesh: answers, from inside Burst jobs, whether a point is in the mesh, how
    /// far its surface is and where a segment enters it, without going through every triangle.
    /// </summary>
    /// <remarks>
    /// "Inside" is the generalized winding number above one half (far branches of the tree are summed up as a dipole), so
    /// a mesh with small holes, overlapping parts or mirrored triangles still has an inside.
    /// </remarks>
    internal struct TriangleBvh : IDisposable
    {
        private const int MaxTrianglesInLeaf = 4;

        // A branch this many of its radii away is close enough to a single dipole.
        private const float DipoleDistance = 2.5f;

        private struct Node
        {
            public float3 Min;
            public float3 Max;

            /// <summary>The first child (the second one follows it) or, in a leaf, the first triangle.</summary>
            public int First;

            /// <summary>Triangles of a leaf; zero in a branch.</summary>
            public int Count;

            public float3 Centre;
            public float Radius;
            public float3 AreaNormal;
        }

        [ReadOnly] private NativeArray<float3> _positions;
        [ReadOnly] private NativeArray<int> _order;
        [ReadOnly] private NativeList<Node> _nodes;

        public float3 Min { get; private set; }
        public float3 Max { get; private set; }

        /// <param name="positions">Three corners per triangle; stays the caller's and must outlive the tree.</param>
        public TriangleBvh(NativeArray<float3> positions, Allocator allocator)
        {
            int count = positions.Length / 3;
            _positions = positions;
            _order = new NativeArray<int>(count, allocator, NativeArrayOptions.UninitializedMemory);
            _nodes = new NativeList<Node>(math.max(1, count), allocator);
            Min = default;
            Max = default;

            new BuildJob { Positions = positions, Order = _order, Nodes = _nodes }.Run();

            Min = _nodes[0].Min;
            Max = _nodes[0].Max;
        }

        public void Dispose()
        {
            _order.Dispose();
            _nodes.Dispose();
        }

        public bool Contains(float3 point)
        {
            if (math.any(point < Min) || math.any(point > Max))
                return false;

            return math.abs(WindingNumber(point)) > 0.5f;
        }

        /// <summary>Distance to the surface, negative inside.</summary>
        public float SignedDistance(float3 point)
        {
            float distance = Distance(point);
            return Contains(point) ? -distance : distance;
        }

        /// <summary>The first hit of the segment, on either side of a triangle.</summary>
        /// <param name="direction">From the start of the segment to its end.</param>
        /// <param name="t">Where on the segment, 0 at its start and 1 at its end.</param>
        /// <param name="normal">Of the triangle, normalized; towards whichever side its winding gives.</param>
        public bool Raycast(float3 origin, float3 direction, out float t, out int triangle, out float3 normal)
        {
            t = 1f;
            triangle = -1;
            normal = default;

            float3 safeDirection = math.select(direction, 1e-20f, math.abs(direction) < 1e-20f);
            float3 inverse = 1f / safeDirection;

            var stack = new FixedList512Bytes<int>();
            stack.Add(0);
            while (stack.Length > 0)
            {
                Node node = _nodes[Pop(ref stack)];
                if (!SegmentHitsBox(origin, inverse, node.Min, node.Max, t))
                    continue;

                if (node.Count == 0)
                {
                    stack.Add(node.First);
                    stack.Add(node.First + 1);
                    continue;
                }

                for (int i = node.First; i < node.First + node.Count; i++)
                {
                    int candidate = _order[i];
                    if (!SegmentHitsTriangle(origin, direction, candidate, out float hit, out float3 cross) || hit > t)
                        continue;

                    t = hit;
                    triangle = candidate;
                    normal = cross;
                }
            }

            normal = math.normalizesafe(normal);
            return triangle >= 0;
        }

        private float Distance(float3 point)
        {
            float best = float.MaxValue;

            var stack = new FixedList512Bytes<int>();
            stack.Add(0);
            while (stack.Length > 0)
            {
                Node node = _nodes[Pop(ref stack)];
                if (BoxDistanceSquared(point, node) >= best)
                    continue;

                if (node.Count > 0)
                {
                    for (int i = node.First; i < node.First + node.Count; i++)
                        best = math.min(best, TriangleDistanceSquared(point, _order[i]));
                    continue;
                }

                // The nearer child last, so that it is taken first and cuts the other one off.
                bool leftIsNearer = BoxDistanceSquared(point, _nodes[node.First])
                                    < BoxDistanceSquared(point, _nodes[node.First + 1]);
                stack.Add(leftIsNearer ? node.First + 1 : node.First);
                stack.Add(leftIsNearer ? node.First : node.First + 1);
            }

            return math.sqrt(best);
        }

        private float WindingNumber(float3 point)
        {
            float solidAngle = 0f;

            var stack = new FixedList512Bytes<int>();
            stack.Add(0);
            while (stack.Length > 0)
            {
                Node node = _nodes[Pop(ref stack)];
                float3 toCentre = node.Centre - point;
                float distance = math.length(toCentre);

                if (distance > node.Radius * DipoleDistance)
                {
                    solidAngle += math.dot(node.AreaNormal, toCentre) / (distance * distance * distance);
                    continue;
                }

                if (node.Count == 0)
                {
                    stack.Add(node.First);
                    stack.Add(node.First + 1);
                    continue;
                }

                for (int i = node.First; i < node.First + node.Count; i++)
                    solidAngle += SolidAngle(point, _order[i]);
            }

            return solidAngle / (4f * math.PI);
        }

        private float SolidAngle(float3 point, int triangle)
        {
            float3 a = _positions[triangle * 3] - point;
            float3 b = _positions[triangle * 3 + 1] - point;
            float3 c = _positions[triangle * 3 + 2] - point;
            float la = math.length(a);
            float lb = math.length(b);
            float lc = math.length(c);

            float numerator = math.dot(a, math.cross(b, c));
            float denominator = la * lb * lc + math.dot(a, b) * lc + math.dot(b, c) * la + math.dot(c, a) * lb;
            return 2f * math.atan2(numerator, denominator);
        }

        private bool SegmentHitsTriangle(float3 origin, float3 direction, int triangle, out float t, out float3 cross)
        {
            // Wide enough for a segment that goes exactly through an edge not to slip between the two triangles.
            const float tolerance = 1e-4f;

            float3 a = _positions[triangle * 3];
            float3 ab = _positions[triangle * 3 + 1] - a;
            float3 ac = _positions[triangle * 3 + 2] - a;
            cross = math.cross(ab, ac);
            t = 0f;

            float determinant = -math.dot(direction, cross);
            if (math.abs(determinant) <= 1e-7f * math.length(direction) * math.length(cross))
                return false;

            float inverse = 1f / determinant;
            float3 fromA = origin - a;
            float3 q = math.cross(fromA, direction);
            float u = math.dot(ac, q) * inverse;
            float v = -math.dot(ab, q) * inverse;
            if (u < -tolerance || v < -tolerance || u + v > 1f + tolerance)
                return false;

            t = math.dot(fromA, cross) * inverse;
            if (t < -tolerance || t > 1f + tolerance)
                return false;

            t = math.saturate(t);
            return true;
        }

        private float TriangleDistanceSquared(float3 point, int triangle)
        {
            float3 a = _positions[triangle * 3];
            float3 b = _positions[triangle * 3 + 1];
            float3 c = _positions[triangle * 3 + 2];
            float3 ab = b - a;
            float3 bc = c - b;
            float3 ca = a - c;
            float3 normal = math.cross(ab, -ca);

            bool isOverFace = math.dot(math.cross(normal, ab), point - a) >= 0f
                              && math.dot(math.cross(normal, bc), point - b) >= 0f
                              && math.dot(math.cross(normal, ca), point - c) >= 0f;
            float areaSquared = math.lengthsq(normal);
            if (isOverFace && areaSquared > 0f)
            {
                float height = math.dot(normal, point - a);
                return height * height / areaSquared;
            }

            return math.min(
                EdgeDistanceSquared(point, a, ab),
                math.min(EdgeDistanceSquared(point, b, bc), EdgeDistanceSquared(point, c, ca)));
        }

        private static float EdgeDistanceSquared(float3 point, float3 start, float3 edge)
        {
            float3 toPoint = point - start;
            float along = math.saturate(math.dot(toPoint, edge) / math.max(math.lengthsq(edge), 1e-30f));
            return math.lengthsq(toPoint - edge * along);
        }

        private static float BoxDistanceSquared(float3 point, in Node node)
        {
            return math.distancesq(point, math.clamp(point, node.Min, node.Max));
        }

        private static bool SegmentHitsBox(float3 origin, float3 inverse, float3 min, float3 max, float end)
        {
            float3 a = (min - origin) * inverse;
            float3 b = (max - origin) * inverse;
            float enter = math.cmax(math.min(a, b));
            float exit = math.cmin(math.max(a, b));
            return math.max(enter, 0f) <= math.min(exit, end) + 1e-4f;
        }

        private static int Pop(ref FixedList512Bytes<int> stack)
        {
            int last = stack[stack.Length - 1];
            stack.Length--;
            return last;
        }

        [BurstCompile]
        private struct BuildJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Positions;
            public NativeArray<int> Order;
            public NativeList<Node> Nodes;

            private struct CentreComparer : IComparer<int>
            {
                [ReadOnly] public NativeArray<float3> Positions;
                public int Axis;

                public int Compare(int x, int y)
                {
                    return Centre(x).CompareTo(Centre(y));
                }

                private float Centre(int triangle)
                {
                    return Positions[triangle * 3][Axis]
                           + Positions[triangle * 3 + 1][Axis]
                           + Positions[triangle * 3 + 2][Axis];
                }
            }

            public void Execute()
            {
                for (int i = 0; i < Order.Length; i++)
                    Order[i] = i;

                Nodes.Add(CreateLeaf(0, Order.Length));

                // Halves of equal size keep the tree as shallow as it can be: the stacks above never run out.
                for (int i = 0; i < Nodes.Length; i++)
                {
                    Node node = Nodes[i];
                    if (node.Count <= MaxTrianglesInLeaf)
                        continue;

                    float3 size = node.Max - node.Min;
                    int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                    Order.GetSubArray(node.First, node.Count)
                        .Sort(new CentreComparer { Positions = Positions, Axis = axis });

                    int half = node.Count / 2;
                    int children = Nodes.Length;
                    Nodes.Add(CreateLeaf(node.First, half));
                    Nodes.Add(CreateLeaf(node.First + half, node.Count - half));

                    node.First = children;
                    node.Count = 0;
                    Nodes[i] = node;
                }
            }

            private Node CreateLeaf(int first, int count)
            {
                var node = new Node { First = first, Count = count, Min = float.MaxValue, Max = float.MinValue };

                float area = 0f;
                for (int i = first; i < first + count; i++)
                {
                    float3 a = Positions[Order[i] * 3];
                    float3 b = Positions[Order[i] * 3 + 1];
                    float3 c = Positions[Order[i] * 3 + 2];
                    node.Min = math.min(node.Min, math.min(a, math.min(b, c)));
                    node.Max = math.max(node.Max, math.max(a, math.max(b, c)));

                    float3 areaNormal = 0.5f * math.cross(b - a, c - a);
                    float triangleArea = math.length(areaNormal);
                    node.AreaNormal += areaNormal;
                    node.Centre += (a + b + c) / 3f * triangleArea;
                    area += triangleArea;
                }

                node.Centre = area > 0f ? node.Centre / area : (node.Min + node.Max) * 0.5f;
                node.Radius = math.length(math.max(node.Max - node.Centre, node.Centre - node.Min));
                return node;
            }
        }
    }
}
