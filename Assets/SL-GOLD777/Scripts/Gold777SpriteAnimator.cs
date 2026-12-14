
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class Gold777SpriteAnimator : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float frameRate = 24f;
    [SerializeField] private bool loop = true;
    [SerializeField] private bool playOnEnable = true;

    private Image targetImage;
    private int currentFrame;
    private float timer;
    private bool isPlaying;

    private void Awake()
    {
        targetImage = GetComponent<Image>();
    }

    private void OnEnable()
    {
        if (playOnEnable)
            Play();
    }

    private void Update()
    {
        if (!isPlaying || frames == null || frames.Length == 0)
            return;

        timer += Time.deltaTime;
        float frameDuration = 1f / frameRate;

        while (timer >= frameDuration && isPlaying)
        {
            timer -= frameDuration;
            currentFrame++;

            if (currentFrame >= frames.Length)
            {
                if (loop)
                    currentFrame = 0;
                else
                {
                    currentFrame = frames.Length - 1;
                    isPlaying = false;
                }
            }

            targetImage.sprite = frames[currentFrame];
        }
    }

    private void Play()
    {
        if (frames == null || frames.Length == 0)
            return;

        currentFrame = 0;
        timer = 0f;
        isPlaying = true;

        if (targetImage == null)
            targetImage = GetComponent<Image>();

        targetImage.sprite = frames[0];
    }

    private void Stop()
    {
        isPlaying = false;
    }
}
