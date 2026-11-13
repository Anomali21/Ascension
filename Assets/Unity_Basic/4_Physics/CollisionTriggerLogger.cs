using UnityEngine;

public class CollisionTriggerLogger : MonoBehaviour
{
    // Called when the collider enters a collision
    private void OnCollisionEnter(Collision collision)
    {
        Debug.Log("<color=blue>Collision Enter detected with: " + collision.gameObject.name + "</color>", this);
    }

    // Called while the collider stays in a collision
    private void OnCollisionStay(Collision collision)
    {
        Debug.Log("<color=blue>Collision Stay detected with: " + collision.gameObject.name + "</color>", this);
    }

    // Called when the collider exits a collision
    private void OnCollisionExit(Collision collision)
    {
        Debug.Log("<color=blue>Collision Exit detected with: " + collision.gameObject.name + "</color>", this);
    }

    // Called when a trigger is entered
    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("<color=green>Trigger Enter detected with: " + other.gameObject.name + "</color>", this);
    }

    // Called while staying inside a trigger
    private void OnTriggerStay(Collider other)
    {
        Debug.Log("<color=green>Trigger Stay detected with: " + other.gameObject.name + "</color>", this);
    }

    // Called when exiting a trigger
    private void OnTriggerExit(Collider other)
    {
        Debug.Log("<color=green>Trigger Exit detected with: " + other.gameObject.name + "</color>", this);
    }
}

