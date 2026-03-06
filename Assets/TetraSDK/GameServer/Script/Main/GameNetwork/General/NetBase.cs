using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace Tetra.GameNetwork.General.Core
{
    public class NetBase : MonoBehaviour
    {
        #region UNITY_FUNCTIONS
        private void Awake()
        {
            BAwake();
        }
        private void Start()
        {
            BStart();
        }
        private void Update()
        {
            BUpdate();
        }
        private void LateUpdate()
        {
            BLateUpdate();
        }
        private void OnEnable()
        {
            BEnable();
        }
        private void OnDisable()
        {
            BDisable();
        }
        #endregion
        #region LIFE_CYCLE
        internal virtual void BAwake()
        {
        }
        internal virtual void BStart()
        {
        }
        internal virtual void BUpdate()
        {
        }
        internal virtual void BNetworkUpdate()
        {
        }
        internal virtual void BLateUpdate()
        {

        }
        internal virtual void BEnable()
        {
        }
        internal virtual void BDisable()
        {
        }
        #endregion
    }

}