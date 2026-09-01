using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 Creeper 模型挂载到 Player → BodyPivot → BodyModel 下
/// 菜单：Tools/Minecraft/挂载 Creeper 模型到 BodyModel
/// 幂等：重复执行会先清掉旧挂载再重新挂，不会重复叠加
/// </summary>
public static class CreeperModelMounter
{
    private const string ModelPath = "Assets/models/Creeper/model.gltf";
    private const float ModelScale = 0.0625f;  // 16 单位 = 1 格 → 缩小 16 倍

    [MenuItem("Tools/Minecraft/挂载 Creeper 模型到 BodyModel")]
    public static void MountCreeperModel()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogError("[CreeperModelMounter] 场景里找不到 Player 根节点");
            return;
        }

        Transform bodyModel = player.transform.Find("BodyPivot/BodyModel");
        if (bodyModel == null)
        {
            Debug.LogError("[CreeperModelMounter] 找不到 BodyPivot/BodyModel，请先完成 Player 层级重构");
            return;
        }

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelAsset == null)
        {
            Debug.LogError($"[CreeperModelMounter] 找不到模型资产：{ModelPath}");
            return;
        }

        // 清理旧挂载
        for (int i = bodyModel.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(bodyModel.GetChild(i).gameObject);
        }

        // 实例化并挂载到 BodyModel 下
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, bodyModel);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one * ModelScale;

        // 模型放到 Player 层（Layer 6），避免射线打到自己 / 第一人称遮挡
        SetLayerRecursively(instance, 6);

        Debug.Log("[CreeperModelMounter] Creeper 模型已挂载到 BodyPivot/BodyModel（scale = 0.0625，Layer = 6）。若朝向不对，请调整 BodyModel 的 Y 轴旋转。");
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }
}
