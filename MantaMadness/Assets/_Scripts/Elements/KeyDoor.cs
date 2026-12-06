using DG.Tweening;
using FMODUnity;
using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;

public enum DoorType
{
    Clam,
    Key,
    Sun,
}

public class KeyDoor : MonoBehaviour, IDataPersistence
{
    [SerializeField] private CollisionRelay relay;

    [SerializeField] private string doorID;
    [SerializeField] private string requiredPickupName;
    [SerializeField] private int requiredClamAmount;
    [SerializeField] private int requiredSunAmount;

    private bool isOpen = false;

    [SerializeField] private UnityEngine.GameObject[] deactivateOnOpen;

    [SerializeField] private CinemachineCamera vcam;
    [SerializeField] private CinemachineBlendDefinition blend;
    [SerializeField] private UnityEngine.GameObject keyVisual;
    [SerializeField] private Transform lockPosition;
    [SerializeField] private ParticleSystem particles;

    public DoorType doorType = DoorType.Key;

    [SerializeField] private TextMeshProUGUI priceText;

    [SerializeField] private float checkInterval;
    [SerializeField] private Transform center;
    [SerializeField] private Vector3 size;
    [SerializeField] private LayerMask playerLayer;

    [SerializeField] protected EventReference keySpawnSFX;
    [SerializeField] protected EventReference keyExplosionSFX;

    public bool isSpecialCheck = false;

    public void LoadData(GameData data)
    {
        data.doorsOpened.TryGetValue(doorID, out isOpen);

        if (isOpen)
        {
            ApplyOpenState();
        }
    }

    public void SaveData(ref GameData data)
    {
        if (data.doorsOpened.ContainsKey(doorID))
        {
            data.doorsOpened.Remove(doorID);
        }

        data.doorsOpened.Add(doorID, isOpen);
    }

    private void Start()
    {
        if (!isSpecialCheck)
        {
            relay.HitCollision += OnPlayerTouchDoor;
        }

        keyVisual.SetActive(false);

        if (doorType == DoorType.Clam)
        {
            SetClamPriceText();
        }
        else if (doorType == DoorType.Sun)
        {
            SetSunPriceText();
        }
    }

    private void OnDisable()
    {
        if (!isSpecialCheck)
        {
            relay.HitCollision -= OnPlayerTouchDoor;
        }
    }

    private void OnPlayerTouchDoor(SimpleController player)
    {
        if (doorType == DoorType.Key)
        {
            if (HasKey() && !isOpen)
            {
                OpenDoor();
            }
            else
            {
                Debug.Log("Door locked, missing key : " + requiredPickupName);
            }
        }

        else if (doorType == DoorType.Clam)
        {
            if (CoinManager.Instance.ClamCollectibleCount >= requiredClamAmount)
            {
                OpenDoor();
                CoinManager.Instance.ClamCollectibleCount -= requiredClamAmount;
            }
            else
            {
                Debug.Log("Not enough clams, you need : " + requiredClamAmount + " clams");
            }
        }

        else if (doorType == DoorType.Sun)
        {
            if (CoinManager.Instance.PickupCoinCount >= requiredSunAmount)
            {
                OpenDoor();
            }
            else
            {
                Debug.Log("Not enough Sujn, you need : " + requiredSunAmount + " clams");
            }
        }


    }

    private bool HasKey()
    {

        bool hasKey = false;
        DataPersistenceManager.Instance.gameData.specialPickups.TryGetValue(requiredPickupName, out hasKey);

        return hasKey;
    }

    private void OpenDoor()
    {
        //foreach(GameObject obj in deactivateOnOpen)
        //{
        //    obj.SetActive(false);
        //}

        //CinematicManager.instance.cinematicPlayer.stopped += OnCinematicFinished;
        //CinematicManager.instance.PlayCinematic(doorCinematic);

        StartCoroutine(OpenDoorSequence());
        Game.Instance.player.ForceLock(true);

        isOpen = true;
    }

    private void ApplyOpenState()
    {
        foreach (UnityEngine.GameObject obj in deactivateOnOpen)
        {
            obj.SetActive(false);
        }
    }

    private IEnumerator OpenDoorSequence()
    {
        Vector3 camStartPos = vcam.transform.position;
        Vector3 startPos = keyVisual.transform.position;
        Vector3 backPos = startPos + Vector3.back * 1f;      // recule de 1 unité
        Vector3 impactPos = startPos + Vector3.forward * 3f; // avance rapidement

        //Activate cam
        CameraManager.Instance.BlendToCamera(vcam, blend);

        //Tween cam movement
        Tween camTween = vcam.transform.DOMove(new Vector3(camStartPos.x, camStartPos.y, camStartPos.z + 5f), 2f).SetEase(Ease.OutQuad);

        yield return camTween.WaitForCompletion();

        keyVisual.SetActive(true);
        keyVisual.transform.localScale = Vector3.zero;

        Tween keyScaleTween = keyVisual.transform.DOScale(Vector3.one, 0.75f).SetEase(Ease.OutElastic);
        RuntimeManager.PlayOneShot(keySpawnSFX, keyVisual.transform.position);

        yield return keyScaleTween.WaitForCompletion();

        Sequence seq = DOTween.Sequence();

        seq.Append(
            keyVisual.transform.DOMove(
                keyVisual.transform.position + Vector3.back * 0.5f,
                0.25f
            ).SetEase(Ease.OutBack)
        );

        seq.Append(
            keyVisual.transform.DOMove(lockPosition.position, 0.2f)
                .SetEase(Ease.InExpo)
        );

        yield return seq.WaitForCompletion();

        keyVisual.SetActive(false);
        RuntimeManager.PlayOneShot(keyExplosionSFX, keyVisual.transform.position);
        particles.Play();

        foreach (UnityEngine.GameObject obj in deactivateOnOpen)
        {
            obj.SetActive(false);
        }

        yield return new WaitForSeconds(1.1f);

        OnCinematicFinished();

        yield return null;
    }

    private void OnCinematicFinished()
    {
        foreach (UnityEngine.GameObject obj in deactivateOnOpen)
        {
            obj.SetActive(false);
        }

        Game.Instance.player.ForceLock(false);

        CameraManager.Instance.ResetCamera(vcam);
        //MantaCameraController.instance.ActivatePlayerCamera();
    }

    private void SetClamPriceText()
    {
        priceText.text = requiredClamAmount.ToString() + " clams";
    }

    private void SetSunPriceText()
    {
        priceText.text = requiredSunAmount.ToString() + " Johnnies";
    }

    private void OnEnable()
    {
        if (isSpecialCheck)
        {
            StartCoroutine(CheckRoutine());
        }
    }
    private IEnumerator CheckRoutine()
    {

        Check();

        WaitForSeconds wait = new WaitForSeconds(checkInterval);

        while (true)
        {
            yield return wait;
            Check();
        }
    }

    public void Check()
    {
        bool isInTunnel = Physics.CheckBox(center.position, size / 2f, center.rotation, playerLayer);

        if (isInTunnel && isOpen == false)
        {
            OnPlayerTouchDoor(Game.Instance.player);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (center == null)
            return;

        Gizmos.matrix = Matrix4x4.TRS(
            center.position,
            center.rotation,
            Vector3.one
        );

        Gizmos.DrawWireCube(Vector3.zero, size);
    }
#endif
}
