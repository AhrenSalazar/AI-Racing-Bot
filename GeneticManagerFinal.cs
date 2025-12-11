using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO; 
using GameAICourse; 
using PathCreation; 

public class GeneticManagerFinal : MonoBehaviour
{
    // settings
    public FuzzyVehicle targetCar;
    public int popSize = 10;
    public float timeLimit = 120f; 
    public float stallTime = 15f; 

    public float mutationRate = 0.05f; 
    public float crossoverRate = 0.7f;
    
    public string saveFile = "GA_Population_Bits.txt";
    public string logFile = "ga_training_log.csv";
    public bool loadFromFile = true;

    // 16 bits total:
    // 0-7 = throttle 
    // 8-15 = steering
    const int genomeLength = 16; 
    
    List<int[]> population = new List<int[]>();
    List<float> fitnessScores = new List<float>();
    
    int currentCarIndex = 0;
    int generation = 1;
    
    Vector3 startPos;
    Quaternion startRot;
    string csvPath;

    
    bool isSimulating = false;
    float currentTimer = 0f;
    float startDist = 0f;

    void Start()
    {
        // set up the csv file path
        csvPath = Application.dataPath + "/" + logFile;
        
        // write the headers for the csv file ONLY if it doesn't exist
        // this way we append to the file instead of deleting it
        if (!File.Exists(csvPath))
        {
            File.WriteAllText(csvPath, "Generation,BestDist,AvgDist\n");
        }

        startPos = targetCar.transform.position;
        startRot = targetCar.transform.rotation;

        string path = Application.dataPath + "/" + saveFile; 
        
        
        if(File.Exists(hiddenPath) && !File.Exists(path))
        {
            File.Copy(hiddenPath, path);
        }
        
        if (loadFromFile && File.Exists(path))
        {
            string[] lines = File.ReadAllLines(path);
            for(int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length < genomeLength) continue;

                // convert string "010101" to array [0,1,0,1,0,1]
                int[] dna = new int[genomeLength];
                for(int b = 0; b < genomeLength; b++)
                {
                    if(line[b] == '1') dna[b] = 1;
                    else dna[b] = 0;
                }
                
                population.Add(dna);
                fitnessScores.Add(0f);
            }
            while(population.Count < popSize) MakeRandomCar();
        }
        else
        {
            for (int i = 0; i < popSize; i++) MakeRandomCar();
        }
        
        // simple delay to let the track load
        Invoke("StartFirstGeneration", 1.0f);
    }

    void MakeRandomCar()
    {
        int[] dna = new int[genomeLength];
        for(int i = 0; i < genomeLength; i++)
        {
            // random 0 or 1
            dna[i] = Random.Range(0, 2);
        }
        population.Add(dna);
        fitnessScores.Add(0f);
    }

    //Bit to int
    int BinToInt(int[] dna, int start, int length)
    {
        int val = 0;
        int power = 1;
        
        // loop backwards from the end of the gene
        for(int i = start + length - 1; i >= start; i--)
        {
            if(dna[i] == 1)
            {
                val += power;
            }
            power *= 2;
        }
        return val;
    }

    // start the loop
    void StartFirstGeneration()
    {
        currentCarIndex = 0;
        Debug.Log("Generation: " + generation);
        StartNextCar();
    }

    // Sets up the car
    void StartNextCar()
    {
        int[] dna = population[currentCarIndex];
        
        // decode gene
        // get throttle number (0-255)
        int throttleInt = BinToInt(dna, 0, 8);
        // get steering number (0-255)
        int steerInt = BinToInt(dna, 8, 8);

        // get multiplers
        float gasMult = 0.5f + (throttleInt / 255.0f); 
        float steerMult = 0.5f + (steerInt / 255.0f);

        // Spawning in
        var tracker = targetCar.GetComponent<PathCreation.Examples.PathTracker>();
        var rb = targetCar.GetComponent<Rigidbody>();
        
        if (generation == 1 && currentCarIndex == 0)
        {
            rb.MovePosition(startPos);
            rb.MoveRotation(startRot);
            tracker.ResetToDistance(5.0f); 
        }
        else if (tracker.pathCreator != null)
        {
            float dist = 5.0f;
            tracker.ResetToDistance(dist);
            Vector3 p = tracker.pathCreator.path.GetPointAtDistance(dist, EndOfPathInstruction.Stop);
            Vector3 d = tracker.pathCreator.path.GetDirectionAtDistance(dist, EndOfPathInstruction.Stop);
            rb.MovePosition(p + Vector3.up * 1.5f);
            rb.MoveRotation(Quaternion.LookRotation(d));
        }
        else
        {
            targetCar.ResetPos();
        }

        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        targetCar.ApplyGenes(gasMult, steerMult);

        // Reset variables for the new run
        startDist = tracker.totalDistanceTravelled;
        currentTimer = 0f;
        isSimulating = true;
    }
    
    void Update()
    {
        if (!isSimulating) return;

        currentTimer += Time.deltaTime;
        
        var tracker = targetCar.GetComponent<PathCreation.Examples.PathTracker>();
        bool crashed = false;
        bool timeIsUp = false;

        // Check crash conditions
        if (targetCar.transform.position.y < -1f) 
        {
            crashed = true;
        }
        if (currentTimer > stallTime && (tracker.totalDistanceTravelled - startDist) < 3f)
        {
            crashed = true; 
        }
        if (currentTimer >= timeLimit)
        {
            timeIsUp = true;
        }

        // If run is over
        if (crashed || timeIsUp)
        {
            // Calculate Score
            float totalDist = tracker.totalDistanceTravelled - startDist;
            if (totalDist < 0) totalDist = 0; 
            float score = totalDist; 
            if(crashed) score *= 0.5f; 
            
            fitnessScores[currentCarIndex] = score;
            Debug.Log("Car " + currentCarIndex + " Score: " + score);

            // Move to next car
            currentCarIndex++;
            isSimulating = false; // pause for a frame

            if (currentCarIndex < popSize)
            {
                StartNextCar();
            }
            else
            {
                // Generation Complete
                Evolve();
                SaveData(); 
                generation++;
                currentCarIndex = 0;
                Debug.Log("Generation: " + generation);
                StartNextCar();
            }
        }
    }

    void SaveData()
    {
        string path = Application.dataPath + "/" + saveFile;
        List<string> lines = new List<string>();
        
        for(int i = 0; i < population.Count; i++)
        {
            int[] dna = population[i];
            string s = "";
            // turn array [1,0,1] into string "101"
            for(int b=0; b<genomeLength; b++)
            {
                s += dna[b].ToString();
            }
            lines.Add(s);
        }
        File.WriteAllLines(path, lines.ToArray());
    }

    void Evolve()
    {
        float bestScore = -1f;
        float totalScore = 0f;
        int bestIndex = 0;
        
        for(int i = 0; i < fitnessScores.Count; i++)
        {
            if(fitnessScores[i] > bestScore) 
            {
                bestScore = fitnessScores[i]; 
                bestIndex = i; 
            }
            totalScore += fitnessScores[i];
        }
        
        float avgScore = totalScore / popSize;
        string logLine = generation + "," + bestScore.ToString("F2") + "," + avgScore.ToString("F2") + "\n";
        
        // append to the csv file
        File.AppendAllText(csvPath, logLine);

        List<int[]> nextGen = new List<int[]>();
        
        // elitism
        int[] winner = (int[])population[bestIndex].Clone();
        nextGen.Add(winner); 

        while(nextGen.Count < popSize)
        {
            int[] p1 = PickParent();
            int[] p2 = PickParent();
            
            int[] child = new int[genomeLength];
            
            // crossover(Single Point)
            // pick a random spot to cut the dna
            if(Random.value < crossoverRate)
            {
                int splitPoint = Random.Range(1, genomeLength - 1);
                for(int k=0; k < genomeLength; k++)
                {
                    if (k < splitPoint) child[k] = p1[k]; // first half from parent 1
                    else child[k] = p2[k]; // second half from parent 2
                }
            }
            else
            {
                child = (int[])p1.Clone();
            }

            // mutation
            for(int k = 0; k < genomeLength; k++)
            {
                if(Random.value < mutationRate) 
                {
                    // flip 
                    if (child[k] == 0) child[k] = 1;
                    else child[k] = 0;
                }
            }
            nextGen.Add(child);
        }
        population = nextGen;
    }

    int[] PickParent()
    {
        float total = 0;
        for(int i = 0; i < fitnessScores.Count; i++) total += fitnessScores[i];
        if(total <= 0) return population[Random.Range(0, popSize)];

        float r = Random.value * total;
        float current = 0;
        
        for(int i = 0; i < popSize; i++)
        {
            current += fitnessScores[i];
            if(current >= r) return population[i];
        }
        return population[population.Count - 1];
    }
}