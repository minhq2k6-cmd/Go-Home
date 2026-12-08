using UnityEngine;

public enum SecretType
{
    Normal = 0,
    Secret1 = 1,
    Secret2 = 2
}

[System.Serializable]
public class HandCardDefinition
{
    [Tooltip("Prefab quy dinh hinh dang va huong that cua la.")]
    public GameObject pathPrefab;
    public SecretType secretType = SecretType.Normal;
}

[System.Serializable]
public class HandBatchDefinition
{
    [Tooltip("Dung 3 la. Chon Normal, Secret1 hoac Secret2 doc lap cho tung la.")]
    public HandCardDefinition[] cards = new HandCardDefinition[]
    {
        new HandCardDefinition(), new HandCardDefinition(), new HandCardDefinition()
    };
}