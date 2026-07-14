#if PASSIVEFILTER_MA
using System.Collections.Generic;
using nadena.dev.ndmf;
using Sebanne.PassiveFilter.Editor.NDMF;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Sebanne.PassiveFilter.Editor.Core
{
    /// <summary>
    /// 方式(b) の反映パス。MA がリアクティブをベイクする前（Transforming.BeforePlugin(MA)）に走り、
    /// ReactiveToggleScanner が判定した初期 ON の単純トグルを「MA の入力を倒す」方式で hidden 化する:
    /// 制御メニューの isDefault=false ＋ 対象 GameObject の activeSelf=false（ビルドクローン上）。
    /// その後 MA が initialState=0 を計算し、scene / base clip / override 層に整合ベイクする。
    /// 初期表示リスト配下の「初期 OFF の単純トグル」は逆方向（isDefault=true ＋ activeSelf=true）で shown 化する。
    /// 複雑系は ReactiveToggleScanner が skip 理由を付けるので、ここでは警告して触らない。
    /// </summary>
    internal static class ReactiveToggleProcessor
    {
        public static void Run(BuildContext ctx)
        {
            var settings = ctx.AvatarRootObject.GetComponent<PassiveFilterSettings>();
            if (settings == null || !settings.Enabled) return;
            PassiveFilterLog.Verbose = settings.VerboseLogging;
            // settings はここでは破棄しない（後段 PassiveFilterProcessor.Run の finally が破棄する）。

            var descriptor = ctx.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
            var showRoots = NormalizeRoots(settings.InitialShow);
            var results = ReactiveToggleScanner.Scan(
                ctx.AvatarRootObject, showRoots, descriptor != null ? descriptor.expressionParameters : null);
            if (results.Count == 0) return;

            var exclusionRoots = NormalizeRoots(settings.Exclusions);

            // 軸1(scope): MA の単純トグルは常にメニュー連動（無条件は #1 で skip 済み）のため、
            //   MenuTogglesOnly / AllToggles のいずれでも対象に含まれる（実質 no-op）。
            // 軸2(base 除外): 方式(b) は定義上 MA 追加分のみを触るため、常に通す（research §4.3）。

            var diagnostics = new List<PassiveFilterDiagnostic>();
            int applied = 0, showApplied = 0, complexSkip = 0, exclSkip = 0;

            foreach (var result in results)
            {
                if (result.SkipReason != null)
                {
                    diagnostics.Add(new PassiveFilterDiagnostic
                    {
                        Category = DiagnosticCategory.MaReactiveSkip,
                        Label = ToggleName(result),
                        Reason = result.SkipReason,
                        ContextObjects = result.Toggle != null
                            ? new List<UnityEngine.Object> { result.Toggle.gameObject }
                            : null,
                    });
                    complexSkip++;
                    continue;
                }

                // 除外: いずれかの対象が除外サブツリー配下ならトグル丸ごとスキップ。
                bool blocked = false;
                foreach (var go in result.Targets)
                {
                    if (IsExcluded(go.transform, exclusionRoots)) { blocked = true; break; }
                }
                if (blocked) { exclSkip++; continue; }

                if (result.IsShowDirection)
                {
                    // apply B（クローン上）: 逆方向は制御メニューを default へ倒し、対象を scene アクティブにする。
                    if (result.MenuItem != null) result.MenuItem.isDefault = true;
                    foreach (var go in result.Targets) go.SetActive(true);

                    showApplied++;
                    PassiveFilterLog.Info(
                        $"[MA] トグル '{ToggleName(result)}' を初期表示へ補正しました（対象 {result.Targets.Count} 件）。");
                    continue;
                }

                // 初期表示リスト重複: 初期 ON トグルの対象が初期表示リスト配下なら hide しない
                // （初期 ON のまま = ユーザー意図どおり）。一部のみ該当は方向を決められず通知スキップ。
                int shownCount = 0;
                foreach (var go in result.Targets)
                    if (IsExcluded(go.transform, showRoots)) shownCount++;
                if (shownCount > 0)
                {
                    if (shownCount == result.Targets.Count)
                    {
                        PassiveFilterLog.Info(
                            $"[MA] トグル '{ToggleName(result)}' は初期表示リスト該当のため非表示化しません。");
                    }
                    else
                    {
                        diagnostics.Add(new PassiveFilterDiagnostic
                        {
                            Category = DiagnosticCategory.ShowPartialSkip,
                            Label = ToggleName(result),
                            Reason = "一部の対象だけ初期表示リストに該当するため方向を判定できずスキップしました",
                            ContextObjects = result.Toggle != null
                                ? new List<UnityEngine.Object> { result.Toggle.gameObject }
                                : null,
                        });
                    }
                    continue;
                }

                // apply A（クローン上）: ルール駆動表示なら制御メニューを非 default へ倒し、
                // 併せて対象を scene 非アクティブにする（scene 由来表示は後者だけでよい）。
                if (result.NeedsFlip && result.MenuItem != null) result.MenuItem.isDefault = false;
                foreach (var go in result.Targets) go.SetActive(false);

                applied++;
                PassiveFilterLog.Info(
                    $"[MA] トグル '{ToggleName(result)}' を初期非表示へ補正しました（対象 {result.Targets.Count} 件）。");
            }

            PassiveFilterLog.Info(
                $"MA リアクティブ完了: 補正 {applied} / show補正 {showApplied} / 複雑スキップ {complexSkip} / 除外 {exclSkip}。");

            // MA パスは summary を出さず（主パス PassiveFilterProcessor が出す）、診断のみ surface。
            PassiveFilterNdmfConsoleReporter.Report(ctx.AvatarRootTransform, diagnostics, null);
        }

        private static string ToggleName(ReactiveToggleResult result)
        {
            return result.Toggle != null ? result.Toggle.gameObject.name : "(unknown)";
        }

        // 除外リスト / 初期表示リストどちらも「指定オブジェクト以下」を表す root 集合に変換する（共通）。
        private static List<Transform> NormalizeRoots(IReadOnlyList<UnityEngine.Object> objects)
        {
            var roots = new List<Transform>();
            if (objects == null) return roots;
            foreach (var obj in objects)
            {
                switch (obj)
                {
                    case null:
                        break;
                    case GameObject go:
                        roots.Add(go.transform);
                        break;
                    case Component comp:
                        roots.Add(comp.transform);
                        break;
                }
            }
            return roots;
        }

        private static bool IsExcluded(Transform target, List<Transform> exclusionRoots)
        {
            foreach (var root in exclusionRoots)
            {
                if (root == null) continue;
                var t = target;
                while (t != null)
                {
                    if (t == root) return true;
                    t = t.parent;
                }
            }
            return false;
        }
    }
}
#endif
