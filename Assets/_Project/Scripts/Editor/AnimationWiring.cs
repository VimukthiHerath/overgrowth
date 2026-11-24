using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Connects Shamim's new animation clips to the agents. His controllers hold the clips as states but only some have
// transitions or parameters, so this adds the missing parameters and transitions (safe to run again) and gives the
// medic an Animator and driver. Guard and drone controllers already work and are left alone.
public static class AnimationWiring
{
    const string DogController = "Assets/Animation/RobotDog.controller";
    const string MedicController = "Assets/Animation/Medic.controller";
    const string MedicPrefab = "Assets/_Project/Medic/Prefabs/Medic.prefab";
    const string DogPrefab = "Assets/_Project/Prefabs/RobotDog.prefab";

    static AnimatorState Find(AnimatorStateMachine sm, string name)
    {
        foreach (var child in sm.states) if (child.state.name == name) return child.state;
        foreach (var sub in sm.stateMachines)
        {
            var found = Find(sub.stateMachine, name);
            if (found != null) return found;
        }
        return null;
    }

    static void Param(AnimatorController c, string name, AnimatorControllerParameterType type)
    {
        if (c.parameters.Any(p => p.name == name)) return;
        c.AddParameter(name, type);
    }

    static void Clear(AnimatorStateMachine sm, params AnimatorState[] states)
    {
        foreach (var s in states)
            if (s != null)
                foreach (var t in s.transitions.ToArray()) s.RemoveTransition(t);
        foreach (var t in sm.anyStateTransitions.ToArray()) sm.RemoveAnyStateTransition(t);
    }

    static AnimatorStateTransition To(AnimatorState from, AnimatorState to, bool exitTime, float exit, float duration,
        params (string param, AnimatorConditionMode mode)[] conditions)
    {
        var t = from.AddTransition(to);
        Configure(t, exitTime, exit, duration, conditions);
        return t;
    }

    static AnimatorStateTransition FromAny(AnimatorStateMachine sm, AnimatorState to, float duration,
        params (string param, AnimatorConditionMode mode)[] conditions)
    {
        var t = sm.AddAnyStateTransition(to);
        t.canTransitionToSelf = false;
        Configure(t, false, 0f, duration, conditions);
        return t;
    }

    static void Configure(AnimatorStateTransition t, bool exitTime, float exit, float duration,
        (string param, AnimatorConditionMode mode)[] conditions)
    {
        t.hasExitTime = exitTime;
        t.exitTime = exit;
        t.duration = duration;
        t.hasFixedDuration = true;
        foreach (var c in conditions) t.AddCondition(c.mode, 0f, c.param);
    }

    [MenuItem("Tools/Animations - Wire Controllers And Prefabs")]
    public static void Run()
    {
        WireDog();
        WireMedic();
        WireMedicPrefab();
        AssetDatabase.SaveAssets();
        Debug.Log("AnimationWiring: dog and medic controllers wired, medic prefab has an Animator and driver.");
    }

    static void WireDog()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(DogController);
        Param(c, "isRunning", AnimatorControllerParameterType.Bool);
        Param(c, "isSleeping", AnimatorControllerParameterType.Bool);
        Param(c, "Dying", AnimatorControllerParameterType.Trigger);
        var sm = c.layers[0].stateMachine;
        var idle = Find(sm, "DogIdleAnim");
        var walk = Find(sm, "DogWalkAnim");
        var run = Find(sm, "DogRunAnim");
        var sleep = Find(sm, "DogSleep");
        var wake = Find(sm, "DogWakeAnim");
        var dying = Find(sm, "DogDying");
        var sniff = Find(sm, "DogSniffAnim");

        // Leave the existing idle / walk / sniff transitions alone; rebuild only what the new states need.
        foreach (var t in sm.anyStateTransitions.ToArray()) sm.RemoveAnyStateTransition(t);
        foreach (var s in new[] { run, sleep, wake, dying })
            foreach (var t in s.transitions.ToArray()) s.RemoveTransition(t);
        foreach (var t in walk.transitions.Where(t => t.destinationState == run).ToArray()) walk.RemoveTransition(t);

        FromAny(sm, dying, 0.1f, ("Dying", AnimatorConditionMode.If));
        FromAny(sm, sleep, 0.2f, ("isSleeping", AnimatorConditionMode.If));
        To(sleep, wake, false, 0f, 0.1f, ("isSleeping", AnimatorConditionMode.IfNot));
        To(wake, idle, true, 0.95f, 0.1f);
        To(walk, run, false, 0f, 0.15f, ("isRunning", AnimatorConditionMode.If));
        To(run, walk, false, 0f, 0.15f, ("isRunning", AnimatorConditionMode.IfNot), ("isWalking", AnimatorConditionMode.If));
        To(run, idle, false, 0f, 0.15f, ("isWalking", AnimatorConditionMode.IfNot));
        EditorUtility.SetDirty(c);
    }

    static void WireMedic()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(MedicController);
        Param(c, "isWalking", AnimatorControllerParameterType.Bool);
        Param(c, "isRunning", AnimatorControllerParameterType.Bool);
        Param(c, "isShooting", AnimatorControllerParameterType.Bool);
        Param(c, "Dying", AnimatorControllerParameterType.Trigger);
        var sm = c.layers[0].stateMachine;
        var idle = Find(sm, "Standing Idle");
        var walk = Find(sm, "Walking");
        var run = Find(sm, "Running");
        var shoot = Find(sm, "Shoot");
        var dying = Find(sm, "Dying");

        Clear(sm, idle, walk, run, shoot, dying);
        sm.defaultState = idle;
        To(idle, walk, false, 0f, 0.15f, ("isWalking", AnimatorConditionMode.If));
        To(walk, idle, false, 0f, 0.15f, ("isWalking", AnimatorConditionMode.IfNot));
        To(walk, run, false, 0f, 0.15f, ("isRunning", AnimatorConditionMode.If));
        To(run, walk, false, 0f, 0.15f, ("isRunning", AnimatorConditionMode.IfNot), ("isWalking", AnimatorConditionMode.If));
        To(run, idle, false, 0f, 0.15f, ("isWalking", AnimatorConditionMode.IfNot));
        FromAny(sm, shoot, 0.1f, ("isShooting", AnimatorConditionMode.If));
        To(shoot, idle, false, 0f, 0.15f, ("isShooting", AnimatorConditionMode.IfNot));
        FromAny(sm, dying, 0.1f, ("Dying", AnimatorConditionMode.If));
        EditorUtility.SetDirty(c);
    }

    static void WireMedicPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(MedicPrefab);
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MedicController);

        // The clips animate bones by path, so the Animator goes on the model object that owns the skeleton.
        Transform model = null;
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // The model root is the direct child of the prefab root that contains the renderer.
            Transform top = smr.transform;
            while (top.parent != null && top.parent != root.transform) top = top.parent;
            model = top;
            break;
        }
        if (model == null) model = root.transform.Find("Body") != null ? root.transform.Find("Body") : root.transform;

        if (!model.TryGetComponent<Animator>(out var animator)) animator = model.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (root.GetComponent<MedicAnimationDriver>() == null) root.AddComponent<MedicAnimationDriver>();

        PrefabUtility.SaveAsPrefabAsset(root, MedicPrefab);
        Debug.Log($"AnimationWiring: medic Animator placed on '{model.name}'.");
        PrefabUtility.UnloadPrefabContents(root);
    }
}
