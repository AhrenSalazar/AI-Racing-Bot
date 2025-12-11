# AI Racing Bot: Genetic Algorithm, & Reinforcement Learning
## By Ahren Salazar, Yahya Aadan and Nebil Ali

This project explores and compares three different AI methodologies for training a self-driving car to navigate a procedural racetrack in Unity. The goal was to evaluate how rule-based systems (Fuzzy Logic), evolutionary optimization (Genetic Algorithms), and reinforcement learning (PPO) perform in a dynamic environment.


## 1. Fuzzy Logic Bot

Our baseline controller is a rule-based system that uses Fuzzy Logic to interpret continuous sensor data and make driving decisions. 

* **Source:** The base implementation was adapted from [FuzzyLogicSelfDrivingTruck](https://github.com/hinsonan/FuzzyLogicSelfDrivingTruck/tree/master).
* **How it Works:**
    * **Inputs:** The car sensors measure distance to the track edge and angle relative to the track center.
    * **Fuzzification:** These crisp inputs are converted into fuzzy sets (e.g., "Slightly Left," "Far Right," "Going Fast").
    * **Inference Rules:** Defined rules such as:
        * `IF Position IS Left AND Direction IS Straight THEN Steer Right`
        * `IF Speed IS Fast AND Approaching Turn THEN Brake`
    * **Defuzzification:** The resulting fuzzy output is converted back into a single crisp value for Steering (-1 to 1) and Throttle (-1 to 1).

---

## 2. Genetic Algorithm (GA)

To improve upon the manually tuned Fuzzy Bot, we implemented a **Genetic Algorithm** to evolve the controller's sensitivity. The GA treats the car's control parameters as bits and evolves them over generations to find the optimal configuration.

### How it Works
* **Genome Representation:** Each bot has a "DNA" string of 16 bits.
    * **First 8 bits:** Determine the **Throttle Sensitivity Multiplier**.
    * **Last 8 bits:** Determine the **Steering Sensitivity Multiplier**.
    * *Mapping:* These binary values are converted to floating-point multipliers (e.g., `0.5x` to `1.5x`).
* **Fitness Function:** `Fitness = Distance Traveled`.
    * Bots are given a **2-minute** time limit.
    * **Crash Penalty:** If a bot hits falls off the track, its fitness score is **halved**. This strongly incentivizes safety alongside speed.
    * **Stall Check:** Bots that fail to move at least 3 meters in the first 15 seconds are killed immediately to save training time.
* **Evolutionary Process:**
    * **Elitism:** The single best bot from each generation is copied automatically to the next generation to prevent regression.
    * **Selection:** We use **Roulette Wheel Selection**, where the probability of being chosen as a parent is proportional to fitness.
    * **Crossover:** We use single-point crossover to combine the bits of two parents.
    * **Mutation:** There is a 5% chance for any bit to flip (0 to 1), introducing random variation to escape a potential local maxima.

### Key Code: Genetic Manager
The GeneticManagerFinal.cs script handles the population management, evaluation loop, and breeding. It includes logic to handle procedural track generation by snapping cars to valid track segments which is given in the AIVehicalNN but was lost when training the GA.


## 3. Reinforcement Learning (RL) with PPO

For our third approach, we utilized Reinforcement Learning, specifically Proximal Policy Optimization (PPO), using the Unity ML-Agents toolkit. Unlike the Fuzzy/GA bots which rely on predefined rules, the RL agent learns its policy entirely from scratch through trial and error. The outline again was provided, and we modified the code to allow it to be controlled by the AI.

## Architecture 

* We trained the agent using the RaceTrack behavior with the following hyperparameters defined in NNVehicle.yaml:
* Trainer: PPO (Proximal Policy Optimization)
* Network: 2 Layers with 256 Hidden Units
* Learning Rate: 0.0003
* Batch Size: 2048
* Buffer Size: 20480
* Time Horizon: 256
* Max Steps: 10,000,000
* Beta (Entropy): 1.0e-3 (Encourages exploration)

## Reward Function
The agent's behavior was shaped using a dense reward function designed to balance speed and safety. The logic is implemented in NNVehicle.cs:

* Speed Reward: Positive reward proportional to forward velocity.
* Survival Bonus: Large reward (+1.0) if the car successfully completes a segment of 30 meters.
* Crash Penalty: Large negative penalty (-1.0) for falling off the track.
* Minimum Speed Penalty: A small continuous penalty (-0.005 per frame) if the car drives slower than 15 km/h. This prevents the agent from learning to "park" safely to avoid crashing.
* Centering Penalty: Small penalty based on distance from the center line to encourage cleaner driving lines.
* Alignment Reward: The speed reward is scaled by the dot product of the car's forward vector and the track's direction, ensuring the car is rewarded only for moving along the track, not drifting sideways.


### The NNVehicle script inherits from the base vehicle class but overrides control for the neural network.


## Usage Instructions

### Download The Environment
### [FuzzyLogicSelfDrivingTruck](https://github.com/hinsonan/FuzzyLogicSelfDrivingTruck/tree/master)



* **Fuzzy/GA:**
* Attach GeneticManagerFinal to an empty GameObject.
* Ensure Load From File is checked to use the evolved population.
* Make sure that you have the fuzzyBot script on the bot.
* When you download it should be automatic but replace the given code with our GA
* Press Play.

* **Reinforcement Learning:**
* Attach the final.onx file to the bot as the model and change the model to inference only

## Conclusion
* Fuzzy Logic: Provided a stable but unoptimized baseline that could navigate simple sections but struggled with speed.

* Genetic Algorithm: Successfully optimized the fuzzy controller. By evolving the sensitivity parameters, the GA found a configuration that allowed for faster travel significantly outperforming the baseline.

* Reinforcement Learning: Demonstrated the capability to learn complex racing lines from scratch. While it required significantly more training time than the GA tuning process, the RL agent developed a more aggressive driving style unconstrained by human-defined rules.
