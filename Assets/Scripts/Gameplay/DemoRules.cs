using UnityEngine;

namespace ScrapFactory
{
    [CreateAssetMenu(menuName = "Scrap Factory/Demo Rules", fileName = "DemoRules")]
    public sealed class DemoRules : ScriptableObject
    {
        [Tooltip("Длительность забега в секундах. Начальная настройка для плейтеста.")]
        [Min(10)] public float duration = 80f;
        [Min(0)] public float countdown = 3f;
        [Tooltip("Множители интервала спавна и гравитации для трёх равных фаз.")]
        public Vector3 intervalFactors = new(1.14f, 1.03f, .91f);
        public Vector3 gravityFactors = new(.77f, .85f, .97f);
        [Tooltip("Первая бомба появляется в третьей фазе после предупреждения.")]
        public bool bombsEnabled = true;
        [Min(4)] public int dropsBetweenBombs = 6;
    }
}
