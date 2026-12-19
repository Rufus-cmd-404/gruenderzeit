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
        const float SteerRate = 3.5f, SteerReturnRate = 6f;
        /// <summary>Zusätzlicher Einschlag für den Schräglauf der Reifen.</summary>
        const float SlipAngleDeg = 4f;
        /// <summary>Lenkradumdrehung je Grad Radeinschlag.</summary>
        const float SteeringRatio = 10f;
        /// <summary>Ablauf nach dem Einsteigen: Tür, dann Anlasser. Erst danach fährt das Fahrzeug.</summary>
        const float DoorSeconds = 0.5f, StarterSeconds = 0.6f;

        [SerializeField] string vehicleId = "van_1";
        [SerializeField] WheelCollider[] wheels = new WheelCollider[4]; // FL, FR, RL, RR
        [SerializeField] Transform[] wheelVisuals = new Transform[4];
        [SerializeField] Transform steeringWheel;
        [SerializeField] Light[] headlights = new Light[0];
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
        public float SteerAngle { get; private set; }
        public bool EngineRunning { get; private set; }
        /// <summary>Der Anlasser dreht gerade.</summary>
        public bool Cranking => !EngineRunning && ignition >= DoorSeconds;
        /// <summary>Liegt auf der Seite oder auf dem Dach.</summary>
        public bool Tipped => transform.up.y < 0.5f;

        Rigidbody body;
        PlayerController occupant;
        Quaternion[] visualOffsets;
        Quaternion steeringWheelRest;
        float wheelbase;
        Vector3 startPosition;
        Quaternion startRotation;
        float steer, distanceAccu, lastCrash, ignition;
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
            steeringWheelRest = steeringWheel.localRotation;
            wheelbase = Mathf.Abs(wheels[0].transform.localPosition.z - wheels[2].transform.localPosition.z);
        }

        /// <summary>Federung und Reifen aus vehicles.json.</summary>
        void ConfigureWheels(VehicleDefinition def)
        {
            body.angularDamping = 0.3f;
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                var spring = w.suspensionSpring;
                spring.spring = (float)def.SpringNPerM;
                spring.damper = (float)def.DamperNsPerM;
                w.suspensionSpring = spring;
                w.forceAppPointDistance = 0.2f; // näher am Schwerpunkt: weniger Wanken
                // Griffiger Anstieg und sanfter Abriss. Hinten etwas mehr Haftung, damit das Heck nicht ausbricht.
                var side = w.sidewaysFriction;
                side.extremumSlip = 0.12f;
                side.extremumValue = 1f;
                side.asymptoteSlip = 0.35f;
                side.asymptoteValue = 0.85f;
                side.stiffness = (float)def.TireGrip * (i < 2 ? 1f : 1.1f);
                w.sidewaysFriction = side;
            }
            wheels[0].ConfigureVehicleSubsteps(5f, 12, 15);
        }

        void Start()
        {
            var def = Def;
            body.centerOfMass = new Vector3(0f, (float)def.CenterOfMassHeight, 0f);
            ConfigureWheels(def);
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
            // Einsteigen geht nur mit F (Interactor)
        }

        public void Enter(PlayerController player)
        {
            if (Occupied || player == null || player.InVehicle || !ToggleAllowed()) return;
            occupant = player;
            Driven = this;
            player.EnterSeat(driverSeat);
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

        /// <summary>Stellt ein umgekipptes Fahrzeug an Ort und Stelle wieder auf die Räder.</summary>
        public void SetUpright()
        {
            if (!Tipped) return;
            Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            var pos = new Vector3(transform.position.x, 0.5f, transform.position.z); // die Karte ist eben
            var rot = Quaternion.LookRotation(flat);
            body.position = pos;
            body.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Game.Show(Game.T("msg.upright"));
        }

        // ---------- Fahren ----------

        /// <summary>Größter Einschlag, der bei diesem Tempo noch sinnvoll ist: Kurvenradius aus erlaubter Querbeschleunigung.</summary>
        float SteerLimit(VehicleDefinition def)
        {
            float v = SpeedKmh / 3.6f;
            if (Mathf.Abs(v) < 1f) return (float)def.MaxSteerDeg;
            float angle = Mathf.Atan(wheelbase * (float)def.MaxLateralG * 9.81f / (v * v)) * Mathf.Rad2Deg + SlipAngleDeg;
            return Mathf.Min((float)def.MaxSteerDeg, angle);
        }

        /// <summary>Stabilisator: drückt das ausgefederte Rad einer Achse nach unten und hält die Karosserie gerade.</summary>
        void AntiRoll(WheelCollider left, WheelCollider right, float force)
        {
            bool groundedL = left.GetGroundHit(out var hitL), groundedR = right.GetGroundHit(out var hitR);
            float travelL = groundedL ? Travel(left, hitL) : 1f, travelR = groundedR ? Travel(right, hitR) : 1f;
            float f = (travelL - travelR) * force;
            if (groundedL) body.AddForceAtPosition(left.transform.up * -f, left.transform.position);
            if (groundedR) body.AddForceAtPosition(right.transform.up * f, right.transform.position);
        }

        /// <summary>0 = ganz eingefedert, 1 = ganz ausgefedert.</summary>
        static float Travel(WheelCollider w, WheelHit hit) =>
            Mathf.Clamp01((-w.transform.InverseTransformPoint(hit.point).y - w.radius) / w.suspensionDistance);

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
            UpdateIgnition();
            foreach (var l in headlights) l.enabled = Occupied && DayCycle.IsDark;
            var kb = Keyboard.current;
            if (Driven == this && !Game.InputBlocked && kb != null && kb.fKey.wasPressedThisFrame) Exit();
        }

        void UpdateIgnition()
        {
            if (!Occupied || !Game.Sim.HasFuel(vehicleId))
            {
                ignition = 0f;
                EngineRunning = false;
            }
            else if (!EngineRunning)
            {
                ignition += Time.deltaTime;
                EngineRunning = ignition >= DoorSeconds + StarterSeconds;
            }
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

            bool powered = hasFuel && (EngineRunning || !Occupied); // ohne Fahrer nur über Testeingaben

            // Raddrehmoment (inkl. Getriebe), fällt mit dem Tempo ab wie bei hochgeschalteten Gängen
            float speedRatio = Mathf.Clamp01(Mathf.Abs(SpeedKmh) / (float)def.MaxSpeedKmh);
            float torque = (float)(def.MotorTorqueNm * Game.Sim.PerformanceFactor(vehicleId)) * (1f - 0.75f * speedRatio);
            float motor = 0f, brake = 0f;
            if (!driven) brake = (float)def.BrakeTorqueNm; // geparkt
            else if (throttle > 0f)
            {
                if (SpeedKmh < -1f) brake = (float)def.BrakeTorqueNm;
                else if (SpeedKmh < def.MaxSpeedKmh && powered) motor = torque * throttle;
            }
            else if (throttle < 0f)
            {
                if (SpeedKmh > 1f) brake = (float)def.BrakeTorqueNm;
                else if (SpeedKmh > -def.MaxReverseKmh && powered) motor = torque * 0.6f * throttle;
            }
            else brake = (float)def.BrakeTorqueNm * 0.03f; // Rollwiderstand, Motorbremse

            // Lenkung: direkt beim Einlenken, schneller zurück zur Mitte, Einschlag nach Tempo begrenzt
            bool returning = Mathf.Abs(steerInput) < 0.01f || steerInput * steer < 0f;
            steer = Mathf.MoveTowards(steer, steerInput, Time.fixedDeltaTime * (returning ? SteerReturnRate : SteerRate));
            SteerAngle = Mathf.MoveTowards(SteerAngle, steer * SteerLimit(def), Time.fixedDeltaTime * 160f);
            steeringWheel.localRotation = steeringWheelRest * Quaternion.Euler(0f, 0f, SteerAngle * SteeringRatio);
            AntiRoll(wheels[0], wheels[1], (float)def.AntiRollN);
            AntiRoll(wheels[2], wheels[3], (float)def.AntiRollN);

            for (int i = 0; i < wheels.Length; i++)
            {
                bool front = i < 2;
                var w = wheels[i];
                if (front) w.steerAngle = SteerAngle;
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
