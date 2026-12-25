#if UNITY_EDITOR
// TRAINEX_MODULAR_V1 compatibility entry points. New subsystems own the work.
public static class TrainexRenderingCalibration {
    public static void Apply() { Trainex.Modular.Workflow.ApplyAll(); }
    public static void ApplyBalancedLighting() { Trainex.Modular.Lighting.Apply(); }
}
#endif