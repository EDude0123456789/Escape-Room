using System.Collections;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;

// Plays the Timeline ending once, freezes normal movement while it plays,
// then saves completion and shows the victory screen.
public class EndingController : MonoBehaviour
{
    public PlayableDirector director;
    public ClickToMove playerMovement;
    public BossEnemy boss;
    public Animator remyAnimator;
    public GameObject remyShot;          // close-up camera on Remy
    public OutdoorManager outdoor;       // for the chair template
    public GameObject smokeShot;         // crane camera on the smoke (last shot of the Timeline)

    public bool SatInChair { get; private set; }

    [Tooltip("How far (m) Remy's hips may sway from his spot while dancing.")]
    public float danceSway = 0.12f;
    Transform hips;
    Vector3 danceSpot;
    bool dancing;
    public float MaxDanceDrift { get; private set; }
    public float RootDrift { get; private set; }

    // The dance clip travels across the floor; keep Remy on his spot by
    // pulling his hips back over it after the animation is applied.
    void LateUpdate()
    {
        if (!dancing || hips == null) return;
        Vector3 off = hips.position - danceSpot; off.y = 0f;
        MaxDanceDrift = Mathf.Max(MaxDanceDrift, off.magnitude);
        if (off.magnitude > danceSway)
            hips.position -= off - off.normalized * danceSway;
    }

    bool played;
    public bool Played => played;

    public void Play()
    {
        if (played) return;   // never triggers twice
        played = true;

        if (playerMovement)
        {
            playerMovement.Stop();
            playerMovement.InputEnabled = false;
        }
        if (boss) boss.Freeze();

        GameHUD.Instance.SetPrompt("");
        GameHUD.Instance.SetObjective("");
        GameManager.Instance.PlayMusic("music_ending");
        if (remyAnimator != null)
        {
            hips = remyAnimator.GetBoneTransform(HumanBodyBones.Hips);
            danceSpot = remyAnimator.transform.position;
            dancing = true;
        }
        director.stopped += OnFinished;
        director.Play();
    }

    void OnFinished(PlayableDirector d)
    {
        director.stopped -= OnFinished;
        dancing = false;
        // The dance can also slide Remy's root away; put him back on his spot
        // so the chair lands under him.
        if (remyAnimator != null)
        {
            Transform remy = remyAnimator.transform;
            RootDrift = Vector3.Distance(new Vector3(remy.position.x, 0f, remy.position.z), new Vector3(danceSpot.x, 0f, danceSpot.z));
            UnityEngine.AI.NavMeshAgent agent = remy.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh) agent.Warp(danceSpot);
            else remy.position = danceSpot;
        }
        if (GameManager.Instance.HasItem(ItemDatabase.Chair) && outdoor != null && outdoor.chairTemplate != null)
            StartCoroutine(SitInChair());
        else
            Finish();
    }

    // Secret ending: after the dance Remy puts the balcony chair down and sits in it.
    IEnumerator SitInChair()
    {
        Transform remy = remyAnimator.transform;
        // The Timeline leaves the crane camera on the smoke active, so switch
        // it off and put the Remy camera somewhere it can actually see him.
        if (smokeShot) smokeShot.SetActive(false);
        if (remyShot)
        {
            // Try a ring of side-on spots (Remy usually faces the furnace) and
            // keep the first one with a clear view of him.
            Vector3 chest = remy.position + Vector3.up * 0.9f;
            Vector3 camPos = Vector3.zero;
            bool found = false;
            foreach (float ang in new[] { 75f, -75f, 50f, -50f, 110f, -110f, 25f, -25f, 150f, -150f, 0f, 180f })
            {
                Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * remy.forward;
                Vector3 p = remy.position + dir * 5.5f + Vector3.up * 2.0f;
                if (!Physics.SphereCast(chest, 0.35f, p - chest, out _, Vector3.Distance(chest, p), ~0, QueryTriggerInteraction.Ignore))
                {
                    camPos = p; found = true; break;
                }
            }
            if (!found) camPos = remy.position + remy.right * 2.5f + Vector3.up * 2.2f;
            remyShot.transform.position = camPos;
            var cm = remyShot.GetComponent<Unity.Cinemachine.CinemachineCamera>();
            if (cm) { cm.Priority.Value = 60; cm.Lens.FieldOfView = 50f; }
            Transform look = remy.Find("RemyLookAt");
            if (look) look.localPosition = Vector3.up * 0.7f;   // seated: aim at his middle
            remyShot.SetActive(true);
        }
        Vector3 back = -remy.forward; back.y = 0f; back.Normalize();
        GameObject chair = Instantiate(outdoor.chairTemplate, remy.position + back * 0.1f, Quaternion.LookRotation(back, Vector3.up));
        chair.name = "RestingChair";
        Destroy(chair.GetComponent<ChairPickup>());
        foreach (Collider col in chair.GetComponentsInChildren<Collider>()) col.enabled = false;
        chair.SetActive(true);
        SatInChair = true;
        GameManager.Instance.PlaySfx("click");
        GameHUD.Instance.Toast("Remy sets down the chair from the lodge balcony and takes a well-earned seat.", 5f);

        remyAnimator.CrossFadeInFixedTime("StandToSit", 0.3f);
        yield return null;
        yield return null;
        float len = Mathf.Max(0.5f, remyAnimator.GetNextAnimatorStateInfo(0).length > 0f
            ? remyAnimator.GetNextAnimatorStateInfo(0).length : remyAnimator.GetCurrentAnimatorStateInfo(0).length);
        yield return new WaitForSeconds(len - 0.3f);
        remyAnimator.CrossFadeInFixedTime("SitIdle", 0.3f);
        yield return new WaitForSeconds(3f);
        Finish();
    }

    void Finish()
    {
        GameManager.Instance.CompleteGame();
        GameManager.Instance.PlaySfx("win");
        ShowVictory();
    }

    void ShowVictory()
    {
        Canvas c = UIFactory.CreateCanvas("VictoryCanvas", 50);
        Image bg = UIFactory.Stretch("Dim", c.transform).gameObject.AddComponent<Image>();
        bg.color = new Color(0, 0, 0, 0.65f);
        Text t = UIFactory.Label("Title", c.transform, "YOU WIN!", 140, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.3f));
        t.rectTransform.anchoredPosition = new Vector2(0, 220);
        t.fontStyle = FontStyle.Bold;
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0.35f, 0.1f, 0f);
        Text s = UIFactory.Label("Sub", c.transform, "The smoke signal was seen and help is on the way.\nRemy escaped the lodge and the mountain maze!\n\nGame completion has been saved.", 40, TextAnchor.MiddleCenter, Color.white);
        s.rectTransform.anchoredPosition = new Vector2(0, 20);
        UIFactory.Button("Menu", c.transform, "Main Menu", new Vector2(0.5f, 0.5f), new Vector2(-230, -220), new Vector2(400, 90),
            () => GameManager.Instance.LoadScene(GameManager.MenuScene), 38);
        UIFactory.Button("Restart", c.transform, "Play Again", new Vector2(0.5f, 0.5f), new Vector2(230, -220), new Vector2(400, 90),
            () => GameManager.Instance.LoadScene(GameManager.Level1Scene), 38);
    }
}
