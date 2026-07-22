using UnityEngine;

public class UnitShredder : MonoBehaviour
{
    private void Update()
    {
        float shredX = transform.position.x;

        for (int i = UnitManager.AllUnits.Count - 1; i >= 0; i--)
        {
            UnitManager unit = UnitManager.AllUnits[i];
            if (unit == null) continue;

            if (unit.transform.position.x <= shredX)
            {
                UnitManager.AllUnits.RemoveAt(i);
                Destroy(unit.gameObject);
            }
        }
    }
}