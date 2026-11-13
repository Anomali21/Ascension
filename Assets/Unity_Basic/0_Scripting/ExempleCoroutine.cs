using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class ExempleCoroutine : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        Invoke("DumbString", 2f);
    }

    // Update is called once per frame
    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool startPressed = Keyboard.current != null && Keyboard.current.qKey.isPressed;
#else
        bool startPressed = Input.GetKey(KeyCode.Q);
#endif
        if (startPressed)
        {
            StartCoroutine(WaitSecondeBeboreAction(DumbString,2f));
        }
    }

    public void DumbString()
    {
        Debug.Log("Dumb String called");
    }

    // Coroutine Example
    IEnumerator WaitSecondeBeboreAction(Action DoAction, float timeInSecondes)
    {
        Debug.Log("Coroutine started.");
        yield return new WaitForSeconds(timeInSecondes); // Wait for 2 seconds
        Debug.Log("Coroutine ended after "+ timeInSecondes+" seconds.");
        DoAction();
    }
}
