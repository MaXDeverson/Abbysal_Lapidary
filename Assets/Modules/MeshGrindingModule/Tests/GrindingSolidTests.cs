using NUnit.Framework;
using UnityEngine;

namespace Game.MeshGrinding.Tests
{
    public sealed class GrindingSolidTests
    {
        private static readonly Pose Origin = new Pose(Vector3.zero, Quaternion.identity);

        private Mesh _result;

        [SetUp]
        public void SetUp()
        {
            _result = new Mesh();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_result);
        }

        [TestCase(PrimitiveType.Cube)]
        [TestCase(PrimitiveType.Sphere)]
        [TestCase(PrimitiveType.Capsule)]
        public void Untouched_KeepsVolumeOfSource(PrimitiveType type)
        {
            Mesh source = GetMesh(type);
            using var solid = new GrindingSolid(source, Vector3.one, 48);

            solid.WriteTo(_result);

            Assert.That(Volume(_result), Is.EqualTo(Volume(source)).Within(1).Percent);
        }

        [Test]
        public void ToolApart_ChangesNothing()
        {
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), Vector3.one, 32);
            using var tool = new ToolShape(GetMesh(PrimitiveType.Cube), Vector3.one);

            Pose pose = At(0f, -1.5f, 0f);

            Assert.That(solid.Grind(tool, Origin, Origin, pose, pose), Is.False);
        }

        [Test]
        public void ToolThatStaysInPlace_CutsOnce()
        {
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), Vector3.one, 32);
            using var tool = new ToolShape(GetMesh(PrimitiveType.Sphere), Vector3.one);

            Pose pose = At(0.1f, -0.6f, 0.2f);

            Assert.That(solid.Grind(tool, Origin, Origin, pose, pose), Is.True);
            Assert.That(solid.Grind(tool, Origin, Origin, pose, pose), Is.False);
        }

        [Test]
        public void CubeTool_LeavesFlatFaceWhereItsSideWas()
        {
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), Vector3.one, 40);
            using var tool = new ToolShape(GetMesh(PrimitiveType.Cube), Vector3.one * 2f);

            // The top of the tool is at -0.2 in the end: three tenths of the cube are gone.
            Assert.That(solid.Grind(tool, Origin, Origin, At(0f, -1.7f, 0f), At(0f, -1.2f, 0f)), Is.True);
            solid.WriteTo(_result);

            Assert.That(_result.bounds.min.y, Is.EqualTo(-0.2f).Within(1e-3f));
            Assert.That(_result.bounds.max.y, Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(Volume(_result), Is.EqualTo(0.7f).Within(1).Percent);
        }

        [Test]
        public void SphereTool_LeavesHollowOfItsShape()
        {
            Mesh sphere = GetMesh(PrimitiveType.Sphere);
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), Vector3.one, 64);
            using var tool = new ToolShape(sphere, Vector3.one * 0.8f);

            Pose pose = At(0f, 0.5f, 0f);
            solid.Grind(tool, Origin, Origin, pose, pose);
            solid.WriteTo(_result);

            float half = Volume(sphere) * 0.8f * 0.8f * 0.8f * 0.5f;
            Assert.That(Volume(_result), Is.EqualTo(1f - half).Within(1).Percent);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void SolidTurnedAndScaled_IsCutInWorldSpace(float mirror)
        {
            var scale = new Vector3(mirror, 2f, 0.5f);
            var pose = new Pose(new Vector3(3f, 1f, -2f), Quaternion.Euler(20f, 50f, -35f));
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), scale, 48);
            using var tool = new ToolShape(GetMesh(PrimitiveType.Cube), Vector3.one * 4f);

            // Takes the half below the middle, along the solid's own Y.
            var toolPose = new Pose(pose.position + pose.rotation * Vector3.down * 2f, pose.rotation);
            solid.Grind(tool, pose, pose, toolPose, toolPose);
            solid.WriteTo(_result);

            Assert.That(_result.bounds.min.y, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(Volume(_result), Is.EqualTo(0.5f).Within(1).Percent);
        }

        [Test]
        public void ThinToolMovingFast_DoesNotJumpOverAnything()
        {
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), Vector3.one * 0.5f, 16);
            using var tool = new ToolShape(GetMesh(PrimitiveType.Cube), new Vector3(2f, 0.1f, 2f));

            solid.Grind(tool, Origin, Origin, At(0f, -0.35f, 0f), At(0f, 0.35f, 0f));
            solid.WriteTo(_result);

            Assert.That(_result.vertexCount, Is.Zero);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void Centre_FollowsWhatIsLeft(float mirror)
        {
            var scale = new Vector3(mirror, 2f, 0.5f);
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), scale, 40);
            using var tool = new ToolShape(GetMesh(PrimitiveType.Cube), Vector3.one * 4f);

            Assert.That(solid.TryFindCentre(out Vector3 centre), Is.True);
            Assert.That(Vector3.Distance(centre, Vector3.zero), Is.LessThan(5e-3f));

            // Takes what is beyond x = 0.1 in the world: the other side of a mirrored mesh.
            Pose pose = At(2.1f, 0f, 0f);
            solid.Grind(tool, Origin, Origin, pose, pose);

            Assert.That(solid.TryFindCentre(out centre), Is.True);
            Assert.That(Vector3.Distance(centre, new Vector3(-0.2f * mirror, 0f, 0f)), Is.LessThan(5e-3f));
        }

        [Test]
        public void Centre_IsNotFoundWhenNothingIsLeft()
        {
            using var solid = new GrindingSolid(GetMesh(PrimitiveType.Cube), Vector3.one, 16);
            using var tool = new ToolShape(GetMesh(PrimitiveType.Cube), Vector3.one * 2f);

            solid.Grind(tool, Origin, Origin, Origin, Origin);

            Assert.That(solid.TryFindCentre(out _), Is.False);
        }

        private static Pose At(float x, float y, float z)
        {
            return new Pose(new Vector3(x, y, z), Quaternion.identity);
        }

        private static Mesh GetMesh(PrimitiveType type)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            Mesh mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        /// <summary>Negative if the triangles are turned the other way than those of the source meshes.</summary>
        private static float Volume(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            float volume = 0f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                volume += Vector3.Dot(a, Vector3.Cross(vertices[triangles[i + 1]], vertices[triangles[i + 2]]));
            }

            return volume / 6f;
        }
    }
}
