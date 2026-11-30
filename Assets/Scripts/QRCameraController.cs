using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Android;
using ZXing;
using ZXing.Common;
using UnityEngine.SceneManagement;

public class QRCameraController : MonoBehaviour
{
    public RawImage cameraPreview;

    public StampManager stampManager;

    [Header("Scan Settings")]
    [Tooltip("스캔 간격(초)")]
    public float scanInterval = 0.3f;

    private WebCamTexture webCamTexture;
    private BarcodeReader barcodeReader;

    private bool isScanning = false;   // 카메라/ZXing 준비가 끝나면 true
    private float scanTimer = 0f;


    IEnumerator Start()
    {
        // =========================
        // 1. 카메라 권한 (사용자가 누를 때까지 최대 15초 대기)
        // =========================

        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            Permission.RequestUserPermission(Permission.Camera);

            float permTimer = 0f;
            while (!Permission.HasUserAuthorizedPermission(Permission.Camera) && permTimer < 15f)
            {
                permTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            Debug.LogError("카메라 권한이 없습니다.");
            yield break;
        }

        Debug.Log("카메라 권한 OK");


        // =========================
        // 2. 카메라 찾기 (후면 우선)
        // =========================

        WebCamDevice[] devices = WebCamTexture.devices;

        if (devices == null || devices.Length == 0)
        {
            Debug.LogError("사용 가능한 카메라가 없습니다.");
            yield break;
        }

        Debug.Log("카메라 개수: " + devices.Length);

        string cameraName = devices[0].name;

        foreach (WebCamDevice device in devices)
        {
            Debug.Log("카메라: " + device.name + " / 전면: " + device.isFrontFacing);

            if (!device.isFrontFacing)
            {
                cameraName = device.name;
                break;
            }
        }

        Debug.Log("선택된 카메라: " + cameraName);


        // =========================
        // 3. RawImage 확인
        // =========================

        if (cameraPreview == null)
        {
            Debug.LogError("Camera Preview가 연결되지 않았습니다.");
            yield break;
        }


        // =========================
        // 4. 카메라 실행 (해상도 요청: 1280x720)
        // =========================

        webCamTexture = new WebCamTexture(cameraName, 1280, 720);
        cameraPreview.texture = webCamTexture;
        webCamTexture.Play();

        Debug.Log("카메라 Play");


        // =========================
        // 5. 카메라 초기화 기다리기
        // =========================

        float timer = 0f;

        while (webCamTexture.width <= 16 && timer < 10f)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        if (webCamTexture.width <= 16)
        {
            Debug.LogError("카메라 초기화 실패");
            yield break;
        }

        Debug.Log("카메라 해상도: " + webCamTexture.width + " x " + webCamTexture.height);


        // =========================
        // 6. 카메라 화면 회전
        // =========================

        cameraPreview.rectTransform.localEulerAngles =
            new Vector3(0, 0, -webCamTexture.videoRotationAngle);


        // =========================
        // 7. 화면 반전
        // =========================

        cameraPreview.rectTransform.localScale =
            webCamTexture.videoVerticallyMirrored
                ? new Vector3(1, -1, 1)
                : new Vector3(1, 1, 1);


        // =========================
        // 8. 카메라 전체 화면 표시
        // =========================

        AspectRatioFitter aspectFitter =
            cameraPreview.GetComponent<AspectRatioFitter>();

        if (aspectFitter != null)
        {
            aspectFitter.enabled = false;
        }

        Canvas.ForceUpdateCanvases();

        RectTransform rt = cameraPreview.rectTransform;
        RectTransform parent = rt.parent as RectTransform;

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;

        // 카메라 회전 여부 확인
        bool rotated = webCamTexture.videoRotationAngle % 180 != 0;

        float targetW = rotated
            ? parent.rect.height : parent.rect.width;

        float targetH = rotated
            ? parent.rect.width : parent.rect.height;

        rt.sizeDelta = new Vector2(targetW, targetH);

        // 영상 비율 유지 및 화면 꽉 채우기
        float texRatio =
            (float)webCamTexture.width / webCamTexture.height;

        float targetRatio = targetW / targetH;

        Rect uv = new Rect(0f, 0f, 1f, 1f);

        if (texRatio > targetRatio)
        {
            float w = targetRatio / texRatio;
            uv = new Rect((1f - w) * 0.5f, 0f, w, 1f);
        }
        else
        {
            float h = texRatio / targetRatio;
            uv = new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }

        cameraPreview.uvRect = uv;


        // =========================
        // 9. ZXing 초기화 (인식률 향상 옵션)
        // =========================

        barcodeReader = new BarcodeReader
        {
            AutoRotate = true,      // 90도 누운 QR도 인식
            TryInverted = true,     // 색 반전 QR도 인식
            Options = new DecodingOptions
            {
                TryHarder = true,
                PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.QR_CODE }
            }
        };

        Debug.Log("ZXing 초기화 완료");


        // =========================
        // 10. QR 스캔 시작 (Update에서 처리)
        // =========================

        scanTimer = 0f;
        isScanning = true;
        Debug.Log("QR 스캔 시작");
    }


    void Update()
    {
        if (!isScanning) return;
        if (webCamTexture == null || !webCamTexture.isPlaying) return;
        if (webCamTexture.width <= 16) return;

        // 카메라 프레임이 새로 갱신됐을 때만 (검은 빈 프레임 방지)
        if (!webCamTexture.didUpdateThisFrame) return;

        // 일정 간격으로만 스캔 (성능)
        scanTimer += Time.deltaTime;
        if (scanTimer < scanInterval) return;
        scanTimer = 0f;

        try
        {
            Color32[] pixels = webCamTexture.GetPixels32();

            Result result = barcodeReader.Decode(
                pixels,
                webCamTexture.width,
                webCamTexture.height
            );

            if (result != null)
            {
                Debug.Log("====================");
                Debug.Log("QR 인식 성공!");
                Debug.Log("QR 내용: " + result.Text);
                Debug.Log("====================");

                QRDetected(result.Text);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("QR 스캔 오류: " + e.Message);
        }
    }


    // =========================
    // QR 인식 후 행동
    // =========================

    void QRDetected(string qrData)
    {
        isScanning = false;

        string dalsuId = qrData.Trim();
        Debug.Log("QR 인식 ID: " + dalsuId);

        // 씬 이동 후에도 유지되는 static 값에 저장
        DalsuSceneContext.SelectedDalsuId = dalsuId;
        DalsuSceneContext.ShowStampOnMap = true; 

        if (stampManager != null)
            stampManager.AddStamp();

        StartCoroutine(LoadARScene());
    }

    IEnumerator LoadARScene()
    {
        // AR 씬에서 카메라를 쓰므로 WebCamTexture를 먼저 완전히 해제
        if (webCamTexture != null)
        {
            if (webCamTexture.isPlaying)
                webCamTexture.Stop();

            if (cameraPreview != null)
                cameraPreview.texture = null;
        }

        yield return null; // 카메라 해제 대기

        SceneManager.LoadScene("QR-AR");
    }

    // =========================
    // 종료
    // =========================

    private void OnDestroy()
    {
        isScanning = false;

        if (webCamTexture != null)
        {
            if (webCamTexture.isPlaying)
            {
                webCamTexture.Stop();
            }

            Destroy(webCamTexture);
        }
    }
}
