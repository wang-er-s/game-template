namespace ET
{
    using System;
    using UnityEngine;

    public class TriggerListener : MonoBehaviour, IGameObjectDestroy
    {
        private Action<long> TriggerEnter;
        private Action<long> TriggerExit;
        private Action<long> TriggerStay;
        private EntityRef<TriggerComponent> triggerComponentER;
        private TriggerComponent triggerComponent => this.triggerComponentER;

        public void Init(TriggerComponent triggerComponent)
        {
            this.triggerComponentER = triggerComponent;
            this.TriggerEnter = (c) =>
            {
                if (this.triggerComponent != null)
                    this.triggerComponent.TriggerEnter(c);
            };
            this.TriggerExit = (c) =>
            {
                if (this.triggerComponent != null)
                    this.triggerComponent.TriggerExit(c);
            };
            this.TriggerStay = (c) =>
            {
                if (this.triggerComponent != null)
                    this.triggerComponent.TriggerStay(c);
            };
        }

        private void OnTriggerEnter(Collider other)
        {
            if (this.TriggerEnter == null) return;
            var unit = other.gameObject.GetComponent<GoConnectedUnitId>();
            if (unit == null || unit.UnitId == 0) return;
            TriggerEnter.Invoke(unit.UnitId);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (this.TriggerEnter == null) return;
            var unit = other.gameObject.GetComponent<GoConnectedUnitId>();
            if (unit == null || unit.UnitId == 0) return;
            TriggerEnter?.Invoke(unit.UnitId);
        }

        private void OnTriggerExit(Collider other)
        {
            if (this.TriggerExit == null) return;
            var unit = other.gameObject.GetComponent<GoConnectedUnitId>();
            if (unit == null || unit.UnitId == 0) return;
            TriggerExit.Invoke(unit.UnitId);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (this.TriggerExit == null) return;
            var unit = other.gameObject.GetComponent<GoConnectedUnitId>();
            if (unit == null || unit.UnitId == 0) return;
            TriggerExit.Invoke(unit.UnitId);
        }

        private void OnTriggerStay(Collider other)
        {
            if (this.TriggerStay == null) return;
            var unit = other.gameObject.GetComponent<GoConnectedUnitId>();
            if (unit == null || unit.UnitId == 0) return;
            TriggerStay.Invoke(unit.UnitId);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (this.TriggerStay == null) return;
            var unit = other.gameObject.GetComponent<GoConnectedUnitId>();
            if (unit == null || unit.UnitId == 0) return;
            TriggerStay.Invoke(unit.UnitId);
        }

        public void OnGoDestroy()
        {
            this.triggerComponentER = default;
            this.TriggerEnter = null;
            this.TriggerExit = null;
            this.TriggerStay = null;
        }
    }
}