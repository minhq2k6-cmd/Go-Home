using UnityEngine;

public class Cell : MonoBehaviour
{
    
    public int gridX;
    public int gridY;
    public PathBlock placedBlock;
    [HideInInspector] public bool isObstacle;
    public bool CanPlaceBlock => !isObstacle && placedBlock == null;
}
