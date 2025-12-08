using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GameAI;

// needed for ml-agents to work without errors
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;

using Tochas.FuzzyLogic;
using Tochas.FuzzyLogic.MembershipFunctions;
using Tochas.FuzzyLogic.Evaluators;
using Tochas.FuzzyLogic.Mergers;
using Tochas.FuzzyLogic.Defuzzers;
using Tochas.FuzzyLogic.Expressions;

namespace GameAICourse
{
    public class FuzzyVehicle : AIVehicleNN 
    {
        // define our fuzzy states
        enum SpeedState { Slow, Medium, Fast }
        enum PositionState { Left, Center, Right }
        enum DirectionState { Left, Center, Right }
        enum TurnAction { Left, Center, Right }
        enum SpeedAction { Brake, Coast, Fast }

        // variables for the fuzzy brain
        FuzzySet<SpeedAction> desiredSpeed;
        FuzzySet<TurnAction> desiredTurn;
        
        FuzzySet<SpeedState> currentSpeed;
        FuzzySet<PositionState> currentPos;
        FuzzySet<DirectionState> currentDir;
        
        FuzzyRuleSet<SpeedAction> speedRules;
        FuzzyRuleSet<TurnAction> turnRules;
        
        FuzzyValueSet inputs1;
        FuzzyValueSet inputs2;

        // these numbers come from the genetic algorithm
        private float throttleMult = 1.0f; 
        private float steeringMult = 1.0f; 

        // this function is called by the genetic manager
        public void ApplyGenes(float t, float s)
        {
            throttleMult = t; 
            steeringMult = s; 
            
            // restart the brain with new settings
            SetupFuzzyLogic();
        }

        protected override void Start()
        {
            base.Start();
            
            // stop the car from resetting automatically
            timeOfStopTimeout = 1000f; 
            Handbrake = false;
        }

        // we need this empty function so ml-agents doesn't break our controls
        public override void OnActionReceived(ActionBuffers actions)
        {
            // do nothing
        }

        // function to keep ml-agents happy
        public override void CollectObservations(VectorSensor sensor)
        {
            sensor.AddObservation(0);
            sensor.AddObservation(0);
            sensor.AddObservation(0);
            sensor.AddObservation(0);
            sensor.AddObservation(0);
        }

        protected override void Awake()
        {
            base.Awake();
            StudentName = "GA Fuzzy Bot";
            IsPlayer = false; 
            SetupFuzzyLogic();
        }

        // Fuzzy Sets
        
        private FuzzySet<SpeedState> MakeSpeedSet()
        {
            // slow is 0-20, medium is 20-80, fast is 50+
            var slow = new ShoulderMembershipFunction(0f, new Coords(0f, 1f), new Coords(20f, 0f), 80f);
            var med = new TriangularMembershipFunction(new Coords(20f, 0f), new Coords(50f, 1f), new Coords(80f, 0f));
            var fast = new ShoulderMembershipFunction(0f, new Coords(50f, 0f), new Coords(80f, 1f), 80f);

            var set = new FuzzySet<SpeedState>();
            set.Set(new FuzzyVariable<SpeedState>(SpeedState.Slow, slow));
            set.Set(new FuzzyVariable<SpeedState>(SpeedState.Medium, med));
            set.Set(new FuzzyVariable<SpeedState>(SpeedState.Fast, fast));
            return set;
        }

        private FuzzySet<PositionState> MakePosSet()
        {
            // left is -2, center is 0, right is +2
            var left = new ShoulderMembershipFunction(-2f, new Coords(-2f, 1f), new Coords(-1f, 0f), 2f);
            var center = new TriangularMembershipFunction(new Coords(-2f, 0f), new Coords(0f, 1f), new Coords(2f, 0f));
            var right = new ShoulderMembershipFunction(-2f, new Coords(1f, 0f), new Coords(2f, 1f), 2f);

            var set = new FuzzySet<PositionState>();
            set.Set(new FuzzyVariable<PositionState>(PositionState.Left, left));
            set.Set(new FuzzyVariable<PositionState>(PositionState.Center, center));
            set.Set(new FuzzyVariable<PositionState>(PositionState.Right, right));
            return set;
        }

        private FuzzySet<DirectionState> MakeDirSet()
        {
            // angle checking
            var left = new ShoulderMembershipFunction(30f, new Coords(30f, 1f), new Coords(6f, 0f), -30f);
            var center = new TriangularMembershipFunction(new Coords(30f, 0f), new Coords(0f, 1f), new Coords(-30f, 0f));
            var right = new ShoulderMembershipFunction(30f, new Coords(-6f, 0f), new Coords(-30f, 1f), -30f);

            var set = new FuzzySet<DirectionState>();
            set.Set(new FuzzyVariable<DirectionState>(DirectionState.Left, left));
            set.Set(new FuzzyVariable<DirectionState>(DirectionState.Center, center));
            set.Set(new FuzzyVariable<DirectionState>(DirectionState.Right, right));
            return set;
        }

        private FuzzySet<SpeedAction> MakeSpeedActionSet()
        {
            var brake = new ShoulderMembershipFunction(-80, new Coords(-30, 1f), new Coords(-10, 0f), 80f);
            var coast = new TriangularMembershipFunction(new Coords(-80f, 0f), new Coords(0f, 1f), new Coords(80f, 0f));
            var fast = new ShoulderMembershipFunction(-80f, new Coords(50f, 0f), new Coords(80f, 1f), 80f);

            var set = new FuzzySet<SpeedAction>();
            set.Set(new FuzzyVariable<SpeedAction>(SpeedAction.Brake, brake));
            set.Set(new FuzzyVariable<SpeedAction>(SpeedAction.Coast, coast));
            set.Set(new FuzzyVariable<SpeedAction>(SpeedAction.Fast, fast));
            return set;
        }

        private FuzzySet<TurnAction> MakeTurnActionSet()
        {
            float s = 1.0f; 
            var left = new ShoulderMembershipFunction(-s, new Coords(-s, 1f), new Coords(-s * 0.25f, 0f), s);
            var center = new TriangularMembershipFunction(new Coords(-s, 0f), new Coords(0f, 1f), new Coords(s, 0f));
            var right = new ShoulderMembershipFunction(-s, new Coords(s * 0.25f, 0f), new Coords(s, 1f), s);

            var set = new FuzzySet<TurnAction>();
            set.Set(new FuzzyVariable<TurnAction>(TurnAction.Left, left));
            set.Set(new FuzzyVariable<TurnAction>(TurnAction.Center, center));
            set.Set(new FuzzyVariable<TurnAction>(TurnAction.Right, right));
            return set;
        }

        // Rules

        private FuzzyRuleSet<SpeedAction> MakeSpeedRules(FuzzySet<SpeedAction> outSet)
        {
            var rules = new FuzzyRule<SpeedAction>[7];
            // if slow and center -> go fast
            rules[0] = SpeedState.Slow.Expr().And(PositionState.Center.Expr()).Then(SpeedAction.Fast);
            // if slow but off center -> coast
            rules[1] = SpeedState.Slow.Expr().And(PositionState.Left.Expr()).Then(SpeedAction.Coast);
            rules[2] = SpeedState.Slow.Expr().And(PositionState.Right.Expr()).Then(SpeedAction.Coast);
            
            // medium speed logic
            rules[3] = SpeedState.Medium.Expr().And(PositionState.Center.Expr()).Then(SpeedAction.Fast);
            rules[4] = SpeedState.Medium.Expr().And(PositionState.Left.Expr()).Then(SpeedAction.Coast);
            rules[5] = SpeedState.Medium.Expr().And(PositionState.Right.Expr()).Then(SpeedAction.Coast);
            
            // if going too fast -> brake
            rules[6] = SpeedState.Fast.Expr().Then(SpeedAction.Brake);
            
            return new FuzzyRuleSet<SpeedAction>(outSet, rules);
        }

        private FuzzyRuleSet<TurnAction> MakeTurnRules(FuzzySet<TurnAction> outSet)
        {
            var rules = new FuzzyRule<TurnAction>[6];
            // steering logic based on direction
            rules[0] = DirectionState.Left.Expr().Then(TurnAction.Right);
            rules[1] = DirectionState.Center.Expr().Then(TurnAction.Center);
            rules[2] = DirectionState.Right.Expr().Then(TurnAction.Left);
            
            // steering logic based on position on road
            rules[3] = PositionState.Left.Expr().Then(TurnAction.Right);
            rules[4] = PositionState.Center.Expr().Then(TurnAction.Center);
            rules[5] = PositionState.Right.Expr().Then(TurnAction.Left);
            
            return new FuzzyRuleSet<TurnAction>(outSet, rules);
        }

        void SetupFuzzyLogic()
        {
            desiredSpeed = MakeSpeedActionSet();
            desiredTurn = MakeTurnActionSet();
            
            currentSpeed = MakeSpeedSet(); 
            currentPos = MakePosSet();
            currentDir = MakeDirSet();
            
            speedRules = MakeSpeedRules(desiredSpeed);
            turnRules = MakeTurnRules(desiredTurn);
            
            inputs1 = new FuzzyValueSet();
            inputs2 = new FuzzyValueSet();
        }

        override protected void Update()
        {
            // make sure its always controlled by AI
            IsPlayer = false; 
            Handbrake = false;

            if(pathTracker == null) return;

            // calculate where we are on the road
            Vector3 diff = transform.position - pathTracker.closestPointOnPath;
            float dist = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), 
                                          new Vector2(pathTracker.closestPointOnPath.x, pathTracker.closestPointOnPath.z));
            
            float angle = Vector3.SignedAngle(diff, pathTracker.closestPointDirectionOnPath, Vector3.up);

            // calculate throttle
            float val = dist;
            if (angle > 0) val = val * -1;
            
            currentPos.Evaluate(val, inputs1);
            currentSpeed.Evaluate(Speed, inputs1);
            
            float rawThrottle = speedRules.Evaluate(inputs1);
            float baseThrottle = rawThrottle / 80f;

            // calculate steering
            float carDir = Vector3.SignedAngle(transform.forward, pathTracker.closestPointDirectionOnPath, Vector3.up);
            
            currentDir.Evaluate(carDir, inputs2);
            currentPos.Evaluate(val, inputs2);
            
            float rawSteer = turnRules.Evaluate(inputs2);
            float baseSteering = rawSteer * 1f;

            // apply the genetic multipliers
            Throttle = baseThrottle * throttleMult;
            Steering = baseSteering * steeringMult;

            base.Update();
        }
    }
}