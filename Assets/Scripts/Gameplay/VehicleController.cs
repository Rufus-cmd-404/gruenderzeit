using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gruenderzeit.Gameplay
{
    /// <summary>
    /// Fahrzeug mit WheelCollidern: einfach, aber glaubwürdig. Werte aus vehicles.json,
    /// Sprit, Schaden und Zustand rechnet die Simulation.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleController : MonoBehaviour, IInteractable
    {
        const float FuelFlushMeters = 10f;
        const float CrashCooldown = 0.5f;

        [SerializeField] string vehicleId = "van_1";
        [SerializeField] WheelCollider[] wheels = new WheelCollider[4]; // FL, FR, RL, RR
        [SerializeField] Transform[] wheelVisuals = new Transform[4];
        [SerializeField] Transform driverSeat;
        [SerializeField] Transform[] exitPoints;
        [SerializeField] float cargoDoorZ = -1.2f;

        /// <summary>Das Fahrzeug, in dem der Spieler gerade sitzt.</summary>
        public static VehicleController Driven { get; private set; }

        /// <summary>Ein- und Aussteigen nutzen dieselbe Taste: höchstens ein Wechsel pro Frame.</summary>
        static int lastToggleFrame = -1;
        static bool ToggleAllowed()
        {
            if (Time.frameCount == lastToggleFrame) return false;
            lastToggleFrame = Time.frameCount;
            return true;
        }

        public string VehicleId => vehicleId;
        public float SpeedKmh { get; private set; }
        public bool Occupied => occupant != null;

        Rigidbody body;
        PlayerController occupant;
        Quaternion[] visualOffsets;
        Vector3 startPosition;
        Quaternion startRotation;
        float steer, distanceAccu, lastCrash;
        bool pendingEnter, outOfFuelShown;
        bool testInput;
        float testThrottle, testSteer;

        GameManager Game => GameManager.Instance;
        VehicleDefinition Def => Game.Sim.Definition(Game.Sim.Vehicle(vehicleId));

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            startPosition = transform.position;
            startRotation = transform.rotation;
            visualOffsets = new Quaternion[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
                visualOffsets[i] = Quaternion.Inverse(wheels[i].transform.rotation) * wheelVisuals[i].rotation;
        }

        void Start()
        {
            var def = Def;
            body.centerOfMass = new Vector3(0f, (float)def.CenterOfMassHeight, 0f);
            Game.SimulationReplaced += RestorePose;
            Game.BeforeSave += StorePose;
            RestorePose();
        }

        void OnDestroy()
        {
            if (Driven == this) Driven = null;
            if (Game == null) return;
            Game.SimulationReplaced -= RestorePose;
            Game.BeforeSave -= StorePose;
        }

        // ---------- Ein- und Aussteigen ----------

        /// <summary>Hinter der Hinterachse steht man am Laderaum.</summary>
        bool AtCargoDoor(Interactor i) => transform.InverseTransformPoint(i.Player.transform.position).z < cargoDoorZ;

        public string GetPrompt(Interactor i)
        {
            if (Occupied) return null;
            if (JobParcel.HeldBy(i) != null) return Game.T("prompt.load");
            int cargo = Game.Sim.CargoCount(vehicleId);
            return cargo > 0 && i.Held == null && AtCargoDoor(i) ? Game.T("prompt.unload", cargo) : Game.T("prompt.enter_vehicle");
        }

        public void Interact(Interactor i)
        {
            var parcel = JobParcel.HeldBy(i);
            if (parcel != null)
            {
                var loaded = Game.Sim.LoadParcel(parcel.JobId, vehicleId);
                if (loaded.Success) i.RemoveHeld();
                Game.Show(loaded);
            }
            else if (i.Held == null && Game.Sim.CargoCount(vehicleId) > 0 && AtCargoDoor(i))
            {
                var unloaded = Game.Sim.UnloadParcel(vehicleId, transform.position.x, transform.position.z, out var jobId);
                if (unloaded.Success) i.TryHold(JobParcel.Spawn(jobId));
                Game.Show(unloaded);
            }
            else Enter(i.Player);
        }

        public void Enter(PlayerController player)
        {
            if (Occupied || player == null || player.InVehicle || !ToggleAllowed()) return;
            occupant = player;
            Driven = this;
            player.EnterSeat(driverSeat);
            GameAudio.Play("car_door");
            Game.Sim.SetPlayerVehicle(vehicleId);
        }

        public void Exit()
        {
            if (!Occupied || !ToggleAllowed()) return;
            var player = occupant;
            occupant = null;
            if (Driven == this) Driven = null;
            Game.Sim.SetPlayerVehicle(null);
            player.LeaveSeat();
            GameAudio.Play("car_door");
            Vector3 exit = exitPoints[0].position;
            foreach (var p in exitPoints)
            {
                if (Physics.CheckCapsule(p.position + Vector3.up * 0.4f, p.position + Vector3.up * 1.5f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                exit = p.position;
                break;
            }
            player.Teleport(exit + Vector3.up * 0.05f, transform.eulerAngles.y);
        }

        // ---------- Speichern ----------

        void StorePose()
        {
            var p = transform.position;
            Game.Sim.Vehicle(vehicleId).Pose = new WorldPose { Valid = true, X = p.x, Y = p.y, Z = p.z, Yaw = transform.eulerAngles.y };
        }

        void RestorePose()
        {
            if (Occupied) { lastToggleFrame = -1; Exit(); }
            lastToggleFrame = -1;
            var pose = Game.Sim.Vehicle(vehicleId).Pose;
            var pos = pose.Valid ? new Vector3((float)pose.X, (float)pose.Y + 0.1f, (float)pose.Z) : startPosition;
            var rot = pose.Valid ? Quaternion.Euler(0f, (float)pose.Yaw, 0f) : startRotation;
            body.position = pos;
            body.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            pendingEnter = Game.Sim.State.Player.InVehicleId == vehicleId;
            outOfFuelShown = false;
        }

        // ---------- Fahren ----------

        /// <summary>Für Tests und spätere KI-Fahrer: Eingabe von außen statt Tastatur.</summary>
        public void SetTestInput(float throttle, float steering)
        {
            testInput = true;
            testThrottle = Mathf.Clamp(throttle, -1f, 1f);
            testSteer = Mathf.Clamp(steering, -1f, 1f);
        }

        void Update()
        {
            if (pendingEnter)
            {
                pendingEnter = false;
                var player = FindFirstObjectByType<PlayerController>();
                Enter(player);
            }
            var kb = Keyboard.current;
            if (Driven == this && !Game.InputBlocked && kb != null && kb.fKey.wasPressedThisFrame) Exit();
        }

        void FixedUpdate()
        {
            var def = Def;
            float mass = (float)(def.MassKg + Game.Sim.CargoKg(vehicleId)); // Ladung macht träge
            if (!Mathf.Approximately(body.mass, mass)) body.mass = mass;
            SpeedKmh = Vector3.Dot(body.linearVelocity, transform.forward) * 3.6f;

            float throttle = 0f, steerInput = 0f;
            bool handbrake = false;
            var kb = Keyboard.current;
            if (testInput) { throttle = testThrottle; steerInput = testSteer; }
            else if (Occupied && !Game.InputBlocked && kb != null)
            {
                if (kb.wKey.isPressed) throttle += 1f;
                if (kb.sKey.isPressed) throttle -= 1f;
                if (kb.dKey.isPressed) steerInput += 1f;
                if (kb.aKey.isPressed) steerInput -= 1f;
                handbrake = kb.spaceKey.isPressed;
            }
            bool driven = Occupied || testInput;

            bool hasFuel = Game.Sim.HasFuel(vehicleId);
            if (!hasFuel && driven && throttle != 0f && !outOfFuelShown) { Game.Show(Game.T("msg.out_of_fuel")); outOfFuelShown = true; }

            // Raddrehmoment (inkl. Getriebe), fällt mit dem Tempo ab wie bei hochgeschalteten Gängen
            float speedRatio = Mathf.Clamp01(Mathf.Abs(SpeedKmh) / (float)def.MaxSpeedKmh);
            float torque = (float)(def.MotorTorqueNm * Game.Sim.PerformanceFactor(vehicleId)) * (1f - 0.75f * speedRatio);
            float motor = 0f, brake = 0f;
            if (!driven) brake = (float)def.BrakeTorqueNm; // geparkt
            else if (throttle > 0f)
            {
                if (SpeedKmh < -1f) brake = (float)def.BrakeTorqueNm;
                else if (SpeedKmh < def.MaxSpeedKmh && hasFuel) motor = torque * throttle;
            }
            else if (throttle < 0f)
            {
                if (SpeedKmh > 1f) brake = (float)def.BrakeTorqueNm;
                else if (SpeedKmh > -def.MaxReverseKmh && hasFuel) motor = torque * 0.6f * throttle;
            }
            else brake = (float)def.BrakeTorqueNm * 0.03f; // Rollwiderstand, Motorbremse

            // Lenkung: weich und bei hohem Tempo geringer
            steer = Mathf.MoveTowards(steer, steerInput, Time.fixedDeltaTime * 2.5f);
            float steerAngle = steer * (float)def.MaxSteerDeg * Mathf.Lerp(1f, 0.35f, Mathf.Abs(SpeedKmh) / 100f);

            for (int i = 0; i < wheels.Length; i++)
            {
                bool front = i < 2;
                var w = wheels[i];
                if (front) w.steerAngle = steerAngle;
                w.motorTorque = front ? motor * 0.5f : 0f; // Frontantrieb
                w.brakeTorque = brake + (!front && handbrake ? (float)def.BrakeTorqueNm : 0f);
                w.GetWorldPose(out var pos, out var rot);
                wheelVisuals[i].SetPositionAndRotation(pos, rot * visualOffsets[i]);
            }

            if (driven)
            {
                distanceAccu += body.linearVelocity.magnitude * Time.fixedDeltaTime;
                if (distanceAccu >= FuelFlushMeters)
                {
                    Game.Sim.Drive(vehicleId, distanceAccu / 1000.0);
                    distanceAccu = 0f;
                }
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (Time.time - lastCrash < CrashCooldown) return;
            // Geschwindigkeitsänderung des Fahrzeugs: leichte Kartons richten kaum Schaden an, Wände schon.
            float deltaKmh = c.impulse.magnitude / body.mass * 3.6f;
            double damage = Game.Sim.ApplyCollision(vehicleId, deltaKmh);
            if (damage <= 0.005) return;
            lastCrash = Time.time;
            GameAudio.Play("crash");
            Game.Show(Game.T("msg.crash", Mathf.RoundToInt((float)damage * 100f)));
        }
    }
}
