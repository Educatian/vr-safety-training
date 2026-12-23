using UnityEngine;

namespace Jobsite.Runtime
{
    public sealed class ControlSupply : MonoBehaviour
    {
        private void Start() => SupplyRack.Dress(this);
    }
}
