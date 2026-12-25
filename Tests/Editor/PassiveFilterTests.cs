using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using NUnit.Framework;
using Sebanne.PassiveFilter;
using Sebanne.PassiveFilter.Editor.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Sebanne.PassiveFilter.Editor.Tests
{
    public sealed class PassiveFilterTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private readonly List<string> _generatedAssetPaths = new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                var obj = _cleanup[i];
                if (obj != null && !EditorUtility.IsPersistent(obj) && !AssetDatabase.Contains(obj))
                {
                    Object.DestroyImmediate(obj);
                }
            }
            _cleanup.Clear();

            for (int i = _generatedAssetPaths.Count - 1; i >= 0; i--)
            {
                var path = _generatedAssetPaths[i];
                if (!string.IsNullOrEmpty(path) && AssetDatabase.LoadMainAssetAtPath(path) != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }
            }
            _generatedAssetPaths.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }

        private void TrackGeneratedAssetIfTemporary(Object asset)
        {
            if (asset == null) return;
            var path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path) && (path.Contains("__Generated") || path.Contains("ZZZ_GeneratedAssets")))
            {
                _generatedAssetPaths.Add(path);
            }
        }

        private AnimationClip CreateConstantActiveClip(string path, float activeValue)
        {
            var clip = Track(new AnimationClip());
            var binding = EditorCurveBinding.FloatCurve(path, typeof(GameObject), "m_IsActive");
            var curve = new AnimationCurve(new Keyframe(0f, activeValue), new Keyframe(1f / 60f, activeValue));
            AnimationUtility.SetEditorCurve(clip, binding, curve);
            return clip;
        }

        private static void AddClassicToggleLayer(
            AnimatorController controller,
            string layerName,
            string paramName,
            string targetPath,
            bool defaultParamValue,
            bool reverseToggle = false)
        {
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = paramName,
                type = AnimatorControllerParameterType.Bool,
                defaultBool = defaultParamValue,
            });

            controller.AddLayer(layerName);
            var layers = controller.layers;
            var sm = layers[layers.Length - 1].stateMachine;

            var offClip = new AnimationClip();
            AnimationUtility.SetEditorCurve(
                offClip,
                EditorCurveBinding.FloatCurve(targetPath, typeof(GameObject), "m_IsActive"),
                new AnimationCurve(new Keyframe(0f, 0f)));

            var onClip = new AnimationClip();
            AnimationUtility.SetEditorCurve(
                onClip,
                EditorCurveBinding.FloatCurve(targetPath, typeof(GameObject), "m_IsActive"),
                new AnimationCurve(new Keyframe(0f, 1f)));

            var offState = sm.AddState("Off");
            offState.motion = offClip;
            var onState = sm.AddState("On");
            onState.motion = onClip;
            sm.defaultState = defaultParamValue ^ reverseToggle ? onState : offState;

            var toOn = sm.AddAnyStateTransition(onState);
            toOn.AddCondition(reverseToggle ? AnimatorConditionMode.IfNot : AnimatorConditionMode.If, 0f, paramName);

            var toOff = sm.AddAnyStateTransition(offState);
            toOff.AddCondition(reverseToggle ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, paramName);
        }

        [Test]
        public void HiddenBindingClassifier_TryClassify_DetectsSupportedTypesAndRejectsOthers()
        {
            Assert.IsTrue(HiddenBindingClassifier.TryClassify(
                EditorCurveBinding.FloatCurve("Prop", typeof(GameObject), "m_IsActive"), out var kind));
            Assert.AreEqual(HideKind.GameObjectActive, kind);

            Assert.IsTrue(HiddenBindingClassifier.TryClassify(
                EditorCurveBinding.FloatCurve("Prop", typeof(MeshRenderer), "m_Enabled"), out kind));
            Assert.AreEqual(HideKind.RendererEnabled, kind);

            Assert.IsTrue(HiddenBindingClassifier.TryClassify(
                EditorCurveBinding.FloatCurve("Prop", typeof(ParticleSystem), "EmissionModule.enabled"), out kind));
            Assert.AreEqual(HideKind.ParticleEmission, kind);

            Assert.IsTrue(HiddenBindingClassifier.TryClassify(
                EditorCurveBinding.FloatCurve("Prop", typeof(Light), "m_Enabled"), out kind));
            Assert.AreEqual(HideKind.LightEnabled, kind);

            Assert.IsTrue(HiddenBindingClassifier.TryClassify(
                EditorCurveBinding.FloatCurve("Prop", typeof(AudioSource), "m_Enabled"), out kind));
            Assert.AreEqual(HideKind.AudioEnabled, kind);

            Assert.IsFalse(HiddenBindingClassifier.TryClassify(
                EditorCurveBinding.FloatCurve("Prop", typeof(Transform), "m_LocalPosition.x"), out _));
        }

        [Test]
        public void HiddenBindingClassifier_TryResolveHidden_ResolvesOffSideAndRejectsConflictingTargets()
        {
            var clipOff = CreateConstantActiveClip("PropA", 0f);
            var clipOn = CreateConstantActiveClip("PropA", 1f);

            var mapOff = HiddenBindingClassifier.GetHideTargets(clipOff);
            var mapOn = HiddenBindingClassifier.GetHideTargets(clipOn);

            Assert.IsTrue(HiddenBindingClassifier.TryResolveHidden(
                mapOff, mapOn, out var hiddenIsFirst, out var targets, out var conflict));
            Assert.IsTrue(hiddenIsFirst);
            Assert.IsNull(conflict);
            Assert.AreEqual(1, targets.Count);
            Assert.AreEqual("PropA", targets[0].Path);

            // 同一ペア内で2対象の0/1方向が逆なら衝突として拒否される
            var mapConflictA = new Dictionary<(string, HideKind), float>
            {
                { ("PropA", HideKind.GameObjectActive), 0f },
                { ("PropB", HideKind.GameObjectActive), 1f },
            };
            var mapConflictB = new Dictionary<(string, HideKind), float>
            {
                { ("PropA", HideKind.GameObjectActive), 1f },
                { ("PropB", HideKind.GameObjectActive), 0f },
            };

            Assert.IsFalse(HiddenBindingClassifier.TryResolveHidden(
                mapConflictA, mapConflictB, out _, out _, out conflict));
            Assert.IsNotNull(conflict);
        }

        [Test]
        public void ToggleScanner_Scan_DetectsClassicAndReverseBoolToggles()
        {
            var ctrl = Track(new AnimatorController());
            AddClassicToggleLayer(ctrl, "NormalLayer", "ToggleNormal", "PropNormal", defaultParamValue: true, reverseToggle: false);
            AddClassicToggleLayer(ctrl, "ReverseLayer", "ToggleReverse", "PropReverse", defaultParamValue: false, reverseToggle: true);

            var boolParams = new HashSet<string> { "ToggleNormal", "ToggleReverse" };
            var diagnostics = new List<PassiveFilterDiagnostic>();
            var results = ToggleScanner.Scan(ctrl, boolParams, diagnostics);

            Assert.AreEqual(0, diagnostics.Count);
            Assert.AreEqual(2, results.Count);

            var normal = results.First(r => r.DriverParam == "ToggleNormal");
            Assert.AreEqual(0f, normal.HiddenValue);
            Assert.AreEqual(1f, normal.ShownValue);
            Assert.IsTrue(normal.CanShow);

            var reverse = results.First(r => r.DriverParam == "ToggleReverse");
            Assert.AreEqual(1f, reverse.HiddenValue);
            Assert.AreEqual(0f, reverse.ShownValue);
            Assert.IsTrue(reverse.CanShow);
        }

        [Test]
        public void PassiveFilterProcessor_NormalToggleHiddenByDefault_RespectsExclusionsAndInitialShowPriority()
        {
            var avatar = Track(new GameObject("PassiveFilterTestAvatar"));
            avatar.AddComponent<Animator>();
            var desc = avatar.AddComponent<VRCAvatarDescriptor>();

            var propHide = new GameObject("PropHide");
            propHide.transform.SetParent(avatar.transform, false);
            propHide.SetActive(true);

            var propExclude = new GameObject("PropExclude");
            propExclude.transform.SetParent(avatar.transform, false);
            propExclude.SetActive(true);

            var propShow = new GameObject("PropShow");
            propShow.transform.SetParent(avatar.transform, false);
            propShow.SetActive(false);

            var propBoth = new GameObject("PropBoth");
            propBoth.transform.SetParent(avatar.transform, false);
            propBoth.SetActive(true);

            var expParams = Track(ScriptableObject.CreateInstance<VRCExpressionParameters>());
            expParams.parameters = new[]
            {
                new VRCExpressionParameters.Parameter { name = "P_Hide", valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 1f },
                new VRCExpressionParameters.Parameter { name = "P_Exclude", valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 1f },
                new VRCExpressionParameters.Parameter { name = "P_Show", valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 0f },
                new VRCExpressionParameters.Parameter { name = "P_Both", valueType = VRCExpressionParameters.ValueType.Bool, defaultValue = 1f },
            };
            desc.customExpressions = true;
            desc.expressionParameters = expParams;

            var menu = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            menu.controls.Add(new VRCExpressionsMenu.Control
            {
                name = "HideToggle",
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "P_Hide" },
                value = 1f,
            });
            menu.controls.Add(new VRCExpressionsMenu.Control
            {
                name = "ExcludeToggle",
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "P_Exclude" },
                value = 1f,
            });
            menu.controls.Add(new VRCExpressionsMenu.Control
            {
                name = "ShowToggle",
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "P_Show" },
                value = 1f,
            });
            menu.controls.Add(new VRCExpressionsMenu.Control
            {
                name = "BothToggle",
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "P_Both" },
                value = 1f,
            });
            desc.expressionsMenu = menu;

            var fx = Track(new AnimatorController());
            AddClassicToggleLayer(fx, "Layer_Hide", "P_Hide", "PropHide", defaultParamValue: true);
            AddClassicToggleLayer(fx, "Layer_Exclude", "P_Exclude", "PropExclude", defaultParamValue: true);
            AddClassicToggleLayer(fx, "Layer_Show", "P_Show", "PropShow", defaultParamValue: false);
            AddClassicToggleLayer(fx, "Layer_Both", "P_Both", "PropBoth", defaultParamValue: true);

            desc.customizeAnimationLayers = true;
            desc.baseAnimationLayers = new[]
            {
                new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = fx, isDefault = false },
            };
            desc.specialAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];

            var settings = avatar.AddComponent<PassiveFilterSettings>();
            var so = new SerializedObject(settings);
            so.FindProperty("baseToggleHandling").enumValueIndex = (int)PassiveFilterSettings.BaseToggleHandling.IncludeBase;
            var exclProp = so.FindProperty("exclusions");
            exclProp.arraySize = 2;
            exclProp.GetArrayElementAtIndex(0).objectReferenceValue = propExclude;
            exclProp.GetArrayElementAtIndex(1).objectReferenceValue = propBoth;
            var showProp = so.FindProperty("initialShow");
            showProp.arraySize = 2;
            showProp.GetArrayElementAtIndex(0).objectReferenceValue = propShow;
            showProp.GetArrayElementAtIndex(1).objectReferenceValue = propBoth;
            so.ApplyModifiedPropertiesWithoutUndo();

            var clone = Track(Object.Instantiate(avatar));
            using (new OverrideTemporaryDirectoryScope(null))
            {
                AvatarProcessor.ProcessAvatar(clone);
            }

            var cloneDesc = clone.GetComponent<VRCAvatarDescriptor>();
            TrackGeneratedAssetIfTemporary(cloneDesc.expressionParameters);
            TrackGeneratedAssetIfTemporary(cloneDesc.expressionsMenu);

            var builtFx = cloneDesc.baseAnimationLayers[0].animatorController as AnimatorController;
            Assert.IsNotNull(builtFx);
            TrackGeneratedAssetIfTemporary(builtFx);

            // 1. 通常トグルは初期非表示化される
            Assert.IsFalse(clone.transform.Find("PropHide").gameObject.activeSelf);
            Assert.IsFalse(builtFx.parameters.First(p => p.name == "P_Hide").defaultBool);
            Assert.AreEqual(0f, cloneDesc.expressionParameters.parameters.First(p => p.name == "P_Hide").defaultValue);

            // 2. 除外リスト配下は触られない（初期 ON のまま）
            Assert.IsTrue(clone.transform.Find("PropExclude").gameObject.activeSelf);
            Assert.IsTrue(builtFx.parameters.First(p => p.name == "P_Exclude").defaultBool);
            Assert.AreEqual(1f, cloneDesc.expressionParameters.parameters.First(p => p.name == "P_Exclude").defaultValue);

            // 3. 初期表示リスト配下は初期表示へ補正される
            Assert.IsTrue(clone.transform.Find("PropShow").gameObject.activeSelf);
            Assert.IsTrue(builtFx.parameters.First(p => p.name == "P_Show").defaultBool);
            Assert.AreEqual(1f, cloneDesc.expressionParameters.parameters.First(p => p.name == "P_Show").defaultValue);

            // 4. 除外リストと初期表示リストの両方に該当した場合は除外が優先され触られない
            Assert.IsTrue(clone.transform.Find("PropBoth").gameObject.activeSelf);
            Assert.IsTrue(builtFx.parameters.First(p => p.name == "P_Both").defaultBool);
            Assert.AreEqual(1f, cloneDesc.expressionParameters.parameters.First(p => p.name == "P_Both").defaultValue);
        }
    }
}
