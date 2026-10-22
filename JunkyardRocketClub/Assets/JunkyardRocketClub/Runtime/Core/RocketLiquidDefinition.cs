using UnityEngine;
namespace JunkyardRocketClub
{
    [CreateAssetMenu(menuName="Junkyard Rocket Club/Liquid")]
    public sealed class RocketLiquidDefinition:ScriptableObject
    {
        public string id,title,description;
        public Color color;
        public float density=1,flowEfficiency=1,carbonation;
        public GameObject containerPrefab;
    }
}
