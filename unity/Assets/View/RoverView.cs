using System.Collections.Generic;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>
    /// Draws the rover. Uses the model at Resources/Rover if there is one, otherwise a stand-in
    /// built from boxes and cylinders. See docs/ROVER_SPEC.md for the parts a model needs.
    /// </summary>
    public sealed class RoverView : MonoBehaviour
    {
        static readonly string[] WheelNames = { "Wheel_FL", "Wheel_FR", "Wheel_BL", "Wheel_BR" };

        public Session Session;

        // The rover's shape as eleven boxes, which the ground shader uses for its shadow.
        readonly List<Vector4> shadowCenters = new List<Vector4>(), shadowHalfSizes = new List<Vector4>();
        readonly List<Transform> wheels = new List<Transform>();
        Material material;
        Transform blade;

        void Start()
        {
            SetShadowShape();
            material = new Material(Resources.Load<Shader>("StandIn"));
            blade = Box("Blade", BladeCenter(RoverSpec.BladeRaised), BladeSize, new Color(0.45f, 0.45f, 0.47f));
            var model = Resources.Load<GameObject>("Rover");
            if (model != null)
            {
                GameObject rover = Instantiate(model, transform, false);
                foreach (Transform part in rover.GetComponentsInChildren<Transform>())
                    if (System.Array.IndexOf(WheelNames, part.name) >= 0)
                        wheels.Add(part);
            }
            else
                BuildStandIn();
        }

        void LateUpdate()
        {
            if (!Session.Running)
                return;
            Session.GetPose(out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position, rotation);
            Shader.SetGlobalMatrix("_ToRover", transform.worldToLocalMatrix);
            RoverState s = Session.State;
            blade.localPosition = BladeCenter(s.BladeDepth);
            shadowCenters[shadowCenters.Count - 1] = blade.localPosition;
            Shader.SetGlobalVectorArray("_RoverCenters", shadowCenters);
            Shader.SetGlobalVector("_MapShift", new Vector2((float)(s.X - TerrainView.StartX) - position.x,
                                                            (float)(s.Y - TerrainView.StartY) - position.z));
            float angle = (float)(Session.State.RimSpeed / RoverSpec.WheelRadius) * Time.deltaTime * Mathf.Rad2Deg;
            foreach (Transform wheel in wheels)
                wheel.Rotate(angle, 0, 0, Space.Self);
        }

        static readonly Vector3 BladeSize = new Vector3((float)RoverSpec.BladeWidth, 0.25f, 0.10f);

        /// <summary>The blade's edge is at its lowest front corner.</summary>
        static Vector3 BladeCenter(double depth) =>
            new Vector3(0, BladeSize.y / 2 - (float)depth, (float)RoverSpec.BladeForward - BladeSize.z / 2);

        void SetShadowShape()
        {
            const float length = (float)RoverSpec.BodyLength, width = (float)RoverSpec.BodyWidth, height = (float)RoverSpec.BodyHeight;
            const float floor = (float)RoverSpec.GroundClearance, mast = (float)RoverSpec.MastHeight;
            const float radius = (float)RoverSpec.WheelRadius;
            Add(new Vector3(0, floor + height / 2, 0), new Vector3(width, height, length));
            Add(new Vector3(-width / 2 - 0.02f, floor + height, 0), new Vector3(0.03f, 0.9f, length));
            Add(new Vector3(width / 2 + 0.02f, floor + height, 0), new Vector3(0.03f, 0.9f, length));
            Add(new Vector3(0, floor + height, -length / 2 - 0.02f), new Vector3(width, 0.9f, 0.03f));
            Add(new Vector3(0, (floor + height + mast) / 2, length / 2 - 0.15f), new Vector3(0.07f, mast - floor - height, 0.07f));
            Add(new Vector3(0, mast, length / 2 - 0.12f), new Vector3(0.4f, 0.14f, 0.14f));
            for (int i = 0; i < 4; i++)
                Add(new Vector3((i % 2 * 2 - 1) * (float)RoverSpec.Track / 2, radius, (1 - i / 2 * 2) * (float)RoverSpec.Wheelbase / 2),
                    new Vector3((float)RoverSpec.WheelWidth, 1.8f * radius, 1.8f * radius));
            Add(BladeCenter(RoverSpec.BladeRaised), BladeSize);
            Shader.SetGlobalVectorArray("_RoverCenters", shadowCenters);
            Shader.SetGlobalVectorArray("_RoverHalfSizes", shadowHalfSizes);

            void Add(Vector3 center, Vector3 size)
            {
                shadowCenters.Add(center);
                shadowHalfSizes.Add(size / 2);
            }
        }

        void BuildStandIn()
        {
            const float length = (float)RoverSpec.BodyLength, width = (float)RoverSpec.BodyWidth, height = (float)RoverSpec.BodyHeight;
            const float floor = (float)RoverSpec.GroundClearance, mast = (float)RoverSpec.MastHeight;
            var gold = new Color(0.75f, 0.55f, 0.25f);
            var panel = new Color(0.08f, 0.10f, 0.25f);
            var metal = new Color(0.45f, 0.45f, 0.47f);
            Box("Body", new Vector3(0, floor + height / 2, 0), new Vector3(width, height, length), gold);
            Box("Panel_L", new Vector3(-width / 2 - 0.02f, floor + height, 0), new Vector3(0.03f, 0.9f, length), panel);
            Box("Panel_R", new Vector3(width / 2 + 0.02f, floor + height, 0), new Vector3(0.03f, 0.9f, length), panel);
            Box("Panel_B", new Vector3(0, floor + height, -length / 2 - 0.02f), new Vector3(width, 0.9f, 0.03f), panel);
            Box("Mast", new Vector3(0, (floor + height + mast) / 2, length / 2 - 0.15f), new Vector3(0.07f, mast - floor - height, 0.07f), metal);
            Box("Cameras", new Vector3(0, mast, length / 2 - 0.12f), new Vector3(0.4f, 0.14f, 0.14f), metal);
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 * 2 - 1, end = 1 - i / 2 * 2;
                Transform wheel = Part(WheelNames[i], Cylinder((float)RoverSpec.WheelRadius, (float)RoverSpec.WheelWidth), metal);
                wheel.localPosition = new Vector3(side * (float)RoverSpec.Track / 2, (float)RoverSpec.WheelRadius, end * (float)RoverSpec.Wheelbase / 2);
                wheels.Add(wheel);
            }
        }

        Transform Box(string partName, Vector3 center, Vector3 size, Color color)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Vector3 normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var u = new Vector3(normal.y, normal.z, normal.x);
                Vector3 v = Vector3.Cross(normal, u);
                AddQuad(vertices, triangles, (normal - u - v) / 2, (normal + u - v) / 2, (normal + u + v) / 2, (normal - u + v) / 2);
            }
            for (int i = 0; i < vertices.Count; i++)
                vertices[i] = Vector3.Scale(vertices[i], size);
            Transform part = Part(partName, ToMesh(vertices, triangles), color);
            part.localPosition = center;
            return part;
        }

        /// <summary>A wheel along the x axis, with raised bars so that its turning is visible.</summary>
        static Mesh Cylinder(float radius, float width)
        {
            const int Sides = 24;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 half = Vector3.right * width / 2;
            for (int i = 0; i < Sides; i++)
            {
                float r = i % 2 == 0 ? radius : radius * 0.92f;
                Vector3 a = Rim(i, r), b = Rim(i + 1, r);
                AddQuad(vertices, triangles, a - half, b - half, b + half, a + half);
                AddQuad(vertices, triangles, half, a + half, b + half, half);
                AddQuad(vertices, triangles, -half, b - half, a - half, -half);
            }
            return ToMesh(vertices, triangles);

            Vector3 Rim(int i, float r)
            {
                float angle = i * 2 * Mathf.PI / Sides;
                return new Vector3(0, Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
            }
        }

        static void AddQuad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = vertices.Count;
            vertices.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        static Mesh ToMesh(List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        Transform Part(string partName, Mesh mesh, Color color)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return part.transform;
        }
    }
}
