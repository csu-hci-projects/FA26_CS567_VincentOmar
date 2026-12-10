using UnityEngine;

public enum PartType
{
    Gear,
    Shaft,
    Handle
}

public class AssemblyPart : MonoBehaviour
{
    public string partID;
    public PartType partType;
}