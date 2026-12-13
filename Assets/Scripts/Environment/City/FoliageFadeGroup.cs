using UnityEngine;

namespace EcoClean.Environment
{
    // Leaves of one tree or bush. FoliageFader makes them see-through while they block the camera's view.
    public sealed class FoliageFadeGroup : MonoBehaviour
    {
        [SerializeField] private Renderer[] leaves;

        public Renderer[] Leaves => leaves;
    }
}
