using System;
using UnityEngine;

public class StartSolverAfterSecondds : MonoBehaviour
{
    [SerializeField] private float startDelay = 10f;
    [SerializeField] private PbfSimulation solver;

    void Start()
    {
        if (solver != null)
        {
            Invoke("EnableSolver", startDelay);
        }
    }

    private void EnableSolver()
    {
        if (solver != null && !solver.enabled)
        {
            solver.enabled = true;
        }

    }
}
