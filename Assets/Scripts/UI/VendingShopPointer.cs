using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Overtime
{
    // Do not register these rows as UI Submit buttons. Mouse selection and
    // checkout are separate and Enter/A must be processed exactly once.
    internal sealed class VendingShopPointer : MonoBehaviour,IPointerEnterHandler,IPointerClickHandler
    {
        internal Action Hover,Press;
        public void OnPointerEnter(PointerEventData e) => Hover?.Invoke();
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left) Press?.Invoke();
        }
    }
}
