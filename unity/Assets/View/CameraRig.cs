using System;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>Follows the rover while driving, or flies freely. Reads all keyboard and mouse input.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        const float Clearance = 0.5f, FlySpeed = 60, FastSpeed = 600, DegreesPerPixel = 0.15f;

        public TerrainView Terrain;
        public Session Session;
        public RoverView Rover;
        public Sunlight Sunlight;

        public bool Flying { get; private set; }

        // In driving mode, yaw is measured from the rover's heading.
        float yaw = 25, pitch = 14, zoom = 7;
        Vector3 lastMouse;

        void Update()
        {
            if (!Session.Running)
                return;
            Look();
            if (Input.GetKeyDown(KeyCode.Tab))
                Switch();
            if (Input.GetKeyDown(KeyCode.R))
                Session.ToggleRecording();
            if (Input.GetKeyDown(KeyCode.P))
                Session.Replay();

            if (Input.GetKeyDown(KeyCode.M))
                Session.StartMission();
            if (Input.GetKeyDown(KeyCode.T))
                Session.ChangeRate();
            if (Input.GetKeyDown(KeyCode.C))
                Session.SaveTelemetry();

            Light();

            float forward = Axis(KeyCode.W, KeyCode.S), side = Axis(KeyCode.D, KeyCode.A);
            Session.Input = Flying ? default : new RoverInput((int)(forward * 100), (int)(side * 100),
                Input.GetKey(KeyCode.G) ? Tool.Dig : Input.GetKey(KeyCode.H) ? Tool.Dump
                : Input.GetKey(KeyCode.Z) ? Tool.Sleep : Tool.None);
            if (Flying)
            {
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
                float speed = Input.GetKey(KeyCode.LeftShift) ? FastSpeed : FlySpeed;
                var direction = new Vector3(side, Axis(KeyCode.E, KeyCode.Q), forward);
                Vector3 next = transform.position + transform.rotation * direction * (speed * Mathf.Min(Time.deltaTime, 0.1f));
                if (Terrain.TryGetGround(next, out _, out _))
                    transform.position = AboveGround(next);
            }
        }

        void LateUpdate()
        {
            if (!Session.Running || Flying)
                return;
            Session.GetPose(out Vector3 position, out Quaternion rotation);
            Vector3 heading = rotation * Vector3.forward;
            float bearing = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
            Vector3 target = position + Vector3.up;
            transform.rotation = Quaternion.Euler(pitch, bearing + yaw, 0);
            transform.position = AboveGround(target - transform.rotation * Vector3.forward * zoom);
        }

        void Look()
        {
            if (Input.GetMouseButtonDown(0))
                lastMouse = Input.mousePosition;
            if (Input.GetMouseButton(0))
            {
                Vector3 moved = Input.mousePosition - lastMouse;
                lastMouse = Input.mousePosition;
                yaw += moved.x * DegreesPerPixel;
                pitch = Mathf.Clamp(pitch - moved.y * DegreesPerPixel, -60, 85);
            }
            zoom = Mathf.Clamp(zoom * Mathf.Pow(0.9f, Input.mouseScrollDelta.y), 3, 60);
        }

        void Light()
        {
            // Hold to move time: 6 hours per second, or 3 days per second with Shift.
            float hours = Axis(KeyCode.Period, KeyCode.Comma) * (Input.GetKey(KeyCode.LeftShift) ? 72 : 6);
            if (hours != 0)
                Session.MoveTime(TimeSpan.FromHours(hours * Time.deltaTime));
            float stops = Axis(KeyCode.RightBracket, KeyCode.LeftBracket) * 3 * Time.deltaTime;
            Sunlight.Exposure = Mathf.Clamp(Sunlight.Exposure + stops, -2, 18);
            if (Input.GetKeyDown(KeyCode.F))
                Sunlight.HelperLight = !Sunlight.HelperLight;
        }

        void Switch()
        {
            Vector3 angles = transform.eulerAngles;
            float heading = Rover.transform.eulerAngles.y;
            Flying = !Flying;
            yaw = Flying ? angles.y : Mathf.DeltaAngle(heading, angles.y);
        }

        Vector3 AboveGround(Vector3 position)
        {
            if (Terrain.TryGetGround(position, out float ground, out _))
                position.y = Mathf.Max(position.y, ground + Clearance);
            return position;
        }

        static float Axis(KeyCode positive, KeyCode negative) =>
            (Input.GetKey(positive) ? 1 : 0) - (Input.GetKey(negative) ? 1 : 0);
    }
}
