using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class frogMove : MonoBehaviour
{
    private float moveSpeed = 5f;
    [SerializeField, Min(1f)] private float sprintMultiplier = 1.5f;
    private Rigidbody2D rb;
    private Vector2 moveInput;
    private Animator animator;
    private bool movementPaused;
    
    [Header("Enter game tutorial")]
    private bool hasPressedLeft;
    private bool hasPressedRight;
    private bool hasPressedUp;
    private bool hasPressedDown;

    public Vector2 MovementIntent => moveInput;
    public bool IsMovementPaused => movementPaused;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();

    }

    // Update is called once per frame
    void Update()
    {
        if (movementPaused)
        {
            if (rb != null)
                rb.linearVelocity = Vector2.zero;

            if (animator != null)
                animator.SetBool("isWalking", false);

            return;
        }

        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");
        moveInput.Normalize();

        bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float currentSpeed = shiftHeld ? moveSpeed * sprintMultiplier : moveSpeed;
        rb.linearVelocity = moveInput * currentSpeed;
        animator.SetBool("isWalking", moveInput != Vector2.zero);

        string currentTutorialStepId = TutorialStepSequence.Instance?.CurrentStepId;

        if (currentTutorialStepId == "MoveHorizontal")
        {
            if (Input.GetKeyDown(KeyCode.A)) hasPressedLeft = true;
            if (Input.GetKeyDown(KeyCode.D)) hasPressedRight = true;

            if (hasPressedLeft && hasPressedRight)
            {
                TutorialStepSequence.Instance?.CompleteStep("MoveHorizontal");
            }
            else if (hasPressedLeft)
            {
                TutorialStepSequence.Instance?.SetHintText("Nice! Now press D to move right too.");
            }
            else if (hasPressedRight)
            {
                TutorialStepSequence.Instance?.SetHintText("Nice! Now press A to move left too.");
            }
        }
        else if (currentTutorialStepId == "MoveVertical")
        {
            if (Input.GetKeyDown(KeyCode.W)) hasPressedUp = true;
            if (Input.GetKeyDown(KeyCode.S)) hasPressedDown = true;

            if (hasPressedUp && hasPressedDown)
            {
                TutorialStepSequence.Instance?.CompleteStep("MoveVertical");
            }
            else if (hasPressedUp)
            {
                TutorialStepSequence.Instance?.SetHintText("Nice! Now press S to move down too.");
            }
            else if (hasPressedDown)
            {
                TutorialStepSequence.Instance?.SetHintText("Nice! Now press W to move up too.");
            }
        }

        if (moveInput != Vector2.zero)
        {
            animator.SetFloat("InputX", moveInput.x);
            animator.SetFloat("InputY", moveInput.y);
        }
        else
        {
            animator.SetFloat("LastInputX", animator.GetFloat("InputX"));
            animator.SetFloat("LastInputY", animator.GetFloat("InputY"));
        }

    }

    public void SetMovementPaused(bool isPaused)
    {
        movementPaused = isPaused;

        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        if (animator == null)
            animator = GetComponent<Animator>();

        if (!movementPaused)
            return;

        moveInput = Vector2.zero;

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        if (animator != null)
            animator.SetBool("isWalking", false);
    }
}
