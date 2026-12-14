using UnityEngine;

public class StickPush : MonoBehaviour
{
    Vector3 initMousePos;
    float maxDragDistance = 2f;
    float defaultDistance = -1.5f;
    bool released = false;
    float releaseAcceleration = 40f; // 40f
    public float releaseVelocity;
    float ballRadius;
    int ticksSinceChange = 0;

    float interpDamping = 2.0f;
    float botThreshold = 0.85f; // percent of maxDragDistance needed for bot to release

    private void Start()
    {
        transform.localPosition = new Vector3(0, 0, defaultDistance);
        ballRadius = gameObject.GetComponentInParent<SphereCollider>().radius;
    }

    private Vector3 getObjectPos()
    {
        return Camera.main.WorldToScreenPoint(new Vector3(0, 0, 0));
    }

    private void Update()
    {
        if (StateHandler.currentState != StateHandler.GameState.SHOOT_CUE && StateHandler.currentState != StateHandler.GameState.CUE_RELEASED)
        {
            ticksSinceChange = 0;
            return;
        }

        ticksSinceChange += 1;

        if (ticksSinceChange < 2)
        {
            return;
        }

        if (!StateHandler.paused)
        {
            bool isBotTurn = StateHandler.singlePlayer && !StateHandler.player1Turn;

            if (!isBotTurn)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    initMousePos = Input.mousePosition - getObjectPos();
                }

                if (Input.GetMouseButton(0))
                {
                    transform.localPosition = new Vector3(0, 0, scalingFunc(-Mathf.Abs(Camera.main.ScreenToWorldPoint(Input.mousePosition - initMousePos).z)));
                }

                if (Input.GetMouseButtonUp(0))
                {
                    released = true;
                    StateHandler.currentState = StateHandler.GameState.CUE_RELEASED;
                }
            }
            else if (StateHandler.currentState == StateHandler.GameState.SHOOT_CUE)
            {
                // Pull the cue BACKWARD (more negative Z) from defaultDistance (-1.5) toward -3.5
                float botPullTargetZ = defaultDistance - maxDragDistance;
                transform.localPosition = Vector3.Lerp(
                    transform.localPosition,
                    new Vector3(0, 0, botPullTargetZ),
                    Time.deltaTime * interpDamping);

                if (transform.localPosition.z <= defaultDistance - maxDragDistance * botThreshold)
                {
                    released = true;
                    StateHandler.currentState = StateHandler.GameState.CUE_RELEASED;
                }
            }
        }

        if (released)
        {
            transform.Translate(Vector3.up * releaseVelocity * Time.deltaTime);
            releaseVelocity += releaseAcceleration * Time.deltaTime;
        }

        if (transform.localPosition.z > -2 * ballRadius)
        {
            released = false;
            StateHandler.currentState = StateHandler.GameState.BALLS_MOVING;
            GetComponentInParent<Rigidbody>().linearVelocity = transform.TransformVector(Vector3.up * releaseVelocity);
            var boomObj = GameObject.Find("boom");
            if (boomObj != null) boomObj.GetComponent<AudioSource>().Play();
            CameraMovement.currentPose = 0;
            CameraMovement.updateCamText();
            Destroy(gameObject);
        }
    }

    private float scalingFunc(float val)
    {
        if (val > 0)
        {
            return defaultDistance;
        }
        else
        {
            return Mathf.Max(maxDragDistance * (Mathf.Exp(val) - 1), val) + defaultDistance;
        }
    }
}
