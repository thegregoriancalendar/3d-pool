using UnityEngine;

public class BallSelect : MonoBehaviour
{
    public GameObject stickPrefab;
    public GameObject leftArrowPrefab;
    public GameObject rightArrowPrefab;

    public GameObject stick;
    public GameObject leftArrow;
    public GameObject rightArrow;

    public float botMovementDamping = 4f;
    public float botToleranceDegrees = 1.5f;

    private void OnMouseDown()
    {
        if (StateHandler.singlePlayer && !StateHandler.player1Turn) return;
        selectTheBall();
    }

    public void selectTheBall()
    {
        if (StateHandler.currentState == StateHandler.GameState.SELECT_BALL)
        {
            stick = Instantiate(stickPrefab, transform);
            rightArrow = Instantiate(rightArrowPrefab, transform.position + new Vector3(0, 0, -2.5f), Quaternion.Euler(new Vector3(-90, 0, 180)));
            leftArrow = Instantiate(leftArrowPrefab, transform.position + new Vector3(0, 0, -2.5f), Quaternion.Euler(new Vector3(90, 180, 180)));
            ArrowDrag.queueBall = gameObject;
            rightArrow.GetComponent<ArrowDrag>().otherArrow = leftArrow;
            leftArrow.GetComponent<ArrowDrag>().otherArrow = rightArrow;
            StateHandler.currentState = StateHandler.GameState.ROTATE_CUE;
        }
    }

    public bool botMove(Vector3 directionVector)
    {
        directionVector.y = 0f;
        if (directionVector.sqrMagnitude < 1e-6f)
        {
            directionVector = Vector3.forward;
        }
        Vector3 targetDir = directionVector.normalized;

        Quaternion leftOffset = Quaternion.Euler(90, 180, 180);
        Quaternion rightOffset = Quaternion.Euler(-90, 0, 180);
        Quaternion targetRot = Quaternion.LookRotation(targetDir, Vector3.up);

        float speed = Mathf.Max(botMovementDamping, 1f) * 90f;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, Time.deltaTime * speed);

        Vector3 lookDirection = transform.forward;
        lookDirection.y = 0f;
        if (lookDirection.sqrMagnitude < 1e-6f) lookDirection = Vector3.forward;
        lookDirection.Normalize();

        Ray positionRay = new Ray(transform.position, lookDirection);

        if (rightArrow != null)
        {
            rightArrow.transform.rotation = transform.rotation * rightOffset;
            rightArrow.transform.position = positionRay.GetPoint(-ArrowDrag.arrowDistance);
            rightArrow.GetComponent<ArrowDrag>().updatePathPlanner();
        }
        if (leftArrow != null)
        {
            leftArrow.transform.rotation = transform.rotation * leftOffset;
            leftArrow.transform.position = positionRay.GetPoint(-ArrowDrag.arrowDistance);
        }

        if (Vector3.Angle(lookDirection, targetDir) <= botToleranceDegrees)
        {
            transform.rotation = targetRot;
            return true;
        }

        return false;
    }
}
