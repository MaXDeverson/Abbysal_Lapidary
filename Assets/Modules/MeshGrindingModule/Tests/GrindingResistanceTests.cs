using NUnit.Framework;
using UnityEngine;

namespace Game.MeshGrinding.Tests
{
    public sealed class GrindingResistanceTests
    {
        private const float DeltaTime = 1f / 60f;

        // Its top is the plane y = 0.
        private static readonly Pose Table = new Pose(Vector3.down * 2f, Quaternion.identity);

        private GrindingSolid _solid;
        private ToolShape _tool;
        private GrindingResistance _resistance;

        [SetUp]
        public void SetUp()
        {
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            _solid = new GrindingSolid(cube, Vector3.one, 32);
            _tool = new ToolShape(cube, Vector3.one * 4f);
            _resistance = new GrindingResistance { MaxSpeed = 1f, VolumePerSecond = 0.2f };
        }

        [TearDown]
        public void TearDown()
        {
            _solid.Dispose();
            _tool.Dispose();
        }

        [Test]
        public void PushedDeep_SinksAsFastAsVolumeIsTaken()
        {
            Pose pose = At(0.5f);
            float volume = 0f;
            for (int i = 0; i < 60; i++)
                volume += Push(ref pose, At(0f)).Volume;

            // A fifth of the cube in a second; its face is one unit wide.
            Assert.That(pose.position.y, Is.EqualTo(0.3f).Within(0.02f));
            Assert.That(volume, Is.EqualTo(0.2f).Within(0.02f));
        }

        [Test]
        public void PushedWithThinPart_IsHeldByMaxSpeed()
        {
            _resistance.VolumePerSecond = 100f;
            _resistance.MaxSpeed = 0.1f;

            Pose pose = At(0.5f);
            for (int i = 0; i < 60; i++)
                Push(ref pose, At(0f));

            Assert.That(pose.position.y, Is.EqualTo(0.4f).Within(0.02f));
        }

        [Test]
        public void NotTouching_MovesFreely()
        {
            Pose pose = At(3f);
            Push(ref pose, At(0.6f));

            Assert.That(pose.Equals(At(0.6f)), Is.True);
        }

        [Test]
        public void PulledAway_ComesOffAtOnce()
        {
            Pose pose = At(0.8f);
            for (int i = 0; i < 5; i++)
                Push(ref pose, At(0f));
            Push(ref pose, At(1.5f));

            Assert.That(pose.Equals(At(1.5f)), Is.True);
        }

        [Test]
        public void Turned_IsHeldBackToo()
        {
            var turned = new Pose(Vector3.up * 0.5f, Quaternion.Euler(0f, 0f, 40f));
            Pose pose = At(0.5f);
            Push(ref pose, turned);

            Assert.That(Quaternion.Angle(pose.rotation, turned.rotation), Is.GreaterThan(30f));
        }

        [Test]
        public void TurnedAroundPivot_KeepsItInPlaceWhenHeldBack()
        {
            var pivot = new Vector3(0.3f, 0.2f, -0.1f);
            _solid.Pivot = pivot;

            Pose pose = At(0.5f);
            Vector3 centre = pose.position + pivot;
            Quaternion wanted = Quaternion.Euler(0f, 0f, 40f);
            for (int i = 0; i < 10; i++)
                Push(ref pose, new Pose(centre - wanted * pivot, wanted));

            Assert.That(Quaternion.Angle(pose.rotation, wanted), Is.InRange(1f, 39f));
            Assert.That(Vector3.Distance(pose.position + pose.rotation * pivot, centre), Is.LessThan(1e-4f));
        }

        [Test]
        public void Contact_IsWhereTheFaceIsCut()
        {
            Pose pose = At(0.5f);
            GrindingContact contact = default;
            for (int i = 0; i < 10; i++)
                contact = Push(ref pose, At(0f));

            Assert.That(Vector3.Distance(contact.Point, Vector3.zero), Is.LessThan(0.02f));
            Assert.That(Vector3.Angle(contact.Normal, Vector3.down), Is.LessThan(1f));

            // Of the disc the square face is taken for.
            Assert.That(contact.Radius, Is.EqualTo(0.577f).Within(0.03f));
        }

        private GrindingContact Push(ref Pose pose, Pose to)
        {
            Pose from = pose;
            pose = to;
            _resistance.Grind(_solid, _tool, from, ref pose, Table, Table, DeltaTime, out GrindingContact contact);
            return contact;
        }

        private static Pose At(float y)
        {
            return new Pose(Vector3.up * y, Quaternion.identity);
        }
    }
}
