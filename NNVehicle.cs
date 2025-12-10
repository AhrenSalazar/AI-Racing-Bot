using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO; 
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;

using GameAI;

namespace GameAICourse
{
    public class NNVehicle : AIVehicleNN
    {
        [Header("NN Stuff")]
        public float EpisodeLenSec = 60f;
        bool episodeEndPending = false;
        float episodeStart = 0f;

        float normSpdFactor = 1f / 200f; 
        float lastDistTraveled = 0f;
        float lastDistSampleTime = 0f;

        public float DB_RewardTotal = 0f;

        private string rlLogPath;
        private int globalEpisodeCount = 0;

        protected override void Awake()
        {
            base.Awake();
            StudentName = "Yahya";
            IsPlayer = false;
        }

        protected override void Start()
        {
            base.Start();
            lastDistTraveled = pathTracker.totalDistanceTravelled;
            lastDistSampleTime = Time.timeSinceLevelLoad;

            rlLogPath = Path.Combine(Application.dataPath, "rl_training_log.csv");
            
            if (!File.Exists(rlLogPath))
            {
                File.WriteAllText(rlLogPath, "Episode,Distance\n");
            }
        }

        void LogEpisode()
        {
            globalEpisodeCount++;
            float totalDist = pathTracker.totalDistanceTravelled;
            File.AppendAllText(rlLogPath, $"{globalEpisodeCount},{totalDist:F2}\n");
        }

        protected void Rewards()
        {
            var episodeTime = Time.timeSinceLevelLoad - episodeStart;

            if (episodeTime > EpisodeLenSec)
            {
                // Survival bonus
                AddReward(1.0f);
                
                // Log data before ending
                LogEpisode(); 
                EndEpisode();
            }
            else
            {
                var r = pathTracker.totalDistanceTravelled - lastDistTraveled;
                var dt = Time.timeSinceLevelLoad - lastDistSampleTime;

                if (!Mathf.Approximately(dt, 0f))
                {
                    var calculatedSpeed = 3.6f * r / dt;


                    // Alignment
                    Vector3 pathForward = pathTracker.closestPointDirectionOnPath;
                    float alignment = Vector3.Dot(transform.forward, pathForward);

                    // Speed Reward
                    float speedReward = calculatedSpeed * normSpdFactor * 0.1f;
                    
                    if (alignment > 0)
                    {
                        AddReward(speedReward * alignment);
                        DB_RewardTotal += (speedReward * alignment);
                    }
                    else
                    {
                        // Punish for going the wrong way
                        AddReward(-0.01f); 
                    }

                    // Centering Penalty
                    float distFromPath = Vector3.Distance(transform.position, pathTracker.closestPointOnPath);
                    float centeringPenalty = distFromPath * 0.005f; 
                    
                    AddReward(-centeringPenalty);
                    DB_RewardTotal -= centeringPenalty;
                }

                lastDistTraveled = pathTracker.totalDistanceTravelled;
                lastDistSampleTime = Time.timeSinceLevelLoad;
            }
        }

        public override void OnEpisodeBegin()
        {
            episodeStart = Time.timeSinceLevelLoad;
            lastDistTraveled = pathTracker.totalDistanceTravelled;
            lastDistSampleTime = episodeStart;
            DB_RewardTotal = 0f;
            episodeEndPending = false;
        }

        protected void NoPunishResetCar()
        {
            base.ResetCar();
            Throttle = 0f;
            Steering = 0f;
            EndEpisode();
        }

        protected override void ResetCar()
        {
            // Log data before reset
            LogEpisode();

            base.ResetCar();
            Throttle = 0f;
            Steering = 0f;
            // penalty for crashing -1.0
            var v = -1.0f;
            AddReward(v);
            DB_RewardTotal += v;
            EndEpisode();
        }

        public override void CollectObservations(VectorSensor sensor)
        {

            // Speed
            sensor.AddObservation(Mathf.Clamp(Speed * normSpdFactor, -1f, 1f));

            Vector3 pathForward = pathTracker.closestPointDirectionOnPath;
            Vector3 carForward = transform.forward;
            Vector3 carPos = transform.position;
            Vector3 pathPos = pathTracker.closestPointOnPath;

            // Alignment
            float directionDot = Vector3.Dot(carForward, pathForward);
            sensor.AddObservation(directionDot); 

            // Heading Error Angle
            float headingError = Vector3.SignedAngle(carForward, pathForward, Vector3.up);
            sensor.AddObservation(headingError / 180f);

            // Lateral Offset
            Vector3 pathRight = Vector3.Cross(Vector3.up, pathForward);
            Vector3 diff = carPos - pathPos;
            float lateralOffset = Vector3.Dot(diff, pathRight);
            sensor.AddObservation(Mathf.Clamp(lateralOffset / 10f, -1f, 1f));

            // Angular Velocity
            sensor.AddObservation(Mathf.Clamp(AngularVelocity.y / 5f, -1f, 1f));
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            var vectorAction = actions.ContinuousActions;
            Steering = vectorAction[0];
            Throttle = vectorAction[1];
        }

        public override void Heuristic(in ActionBuffers actionsOut)
        {
            var continuousActionsOut = actionsOut.ContinuousActions;
            continuousActionsOut[0] = Input.GetAxis("Horizontal"); 
            continuousActionsOut[1] = Input.GetAxis("Vertical");
        }

        override protected void Update()
        {
            if(episodeEndPending)
            {
                NoPunishResetCar();
                episodeEndPending = false;
            }
            base.Update();
        }
    }
}