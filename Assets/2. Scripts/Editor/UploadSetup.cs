// 기록을 받을 구글 스크립트 주소를 적는 창. 주소는 깃에 올라가지 않는 파일에 남는다.
using System.IO;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public class UploadSetup : EditorWindow
{
    private const string FILE = "Assets/Resources/record_upload.txt";
    private string address = "";

    [MenuItem("LineTactics/기록 전송 주소 설정")]
    private static void Open()
    {
        var window = GetWindow<UploadSetup>("기록 전송");
        window.address = File.Exists(FILE) ? File.ReadAllText(FILE).Trim() : "";
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("구글 Apps Script 웹 앱 주소(https://script.google.com/.../exec)를 붙여 넣고 저장하세요. 그 뒤에 만든 빌드부터 기록이 전송됩니다.", MessageType.Info);
        address = EditorGUILayout.TextField("주소", address);
        bool good = address.Trim().StartsWith("https://");
        using (new EditorGUI.DisabledScope(!good))
        {
            if (GUILayout.Button("저장"))
            {
                Directory.CreateDirectory("Assets/Resources");
                File.WriteAllText(FILE, address.Trim());
                AssetDatabase.Refresh();
                ShowNotification(new GUIContent("저장했습니다"));
            }
            if (GUILayout.Button("연결 확인 (브라우저로 열기)")) Application.OpenURL(address.Trim());
        }
    }
}
#endif
