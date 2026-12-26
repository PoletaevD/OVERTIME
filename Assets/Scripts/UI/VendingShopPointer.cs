using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Overtime
{
    // Do not register these rows as UI Submit buttons. Mouse selection and
    // checkout are separate and Enter/A must be processed exactly once.
    internal sealed class VendingShopPointer : MonoBehaviour,IPointerClickHandler
    {
        internal Action Press;
        internal bool IgnoreRepeatClicks;
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left && (!IgnoreRepeatClicks || e.clickCount<=1)) Press?.Invoke();
        }
    }
}
