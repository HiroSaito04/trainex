// TRAINEX_CENTRAL_BUILD_V1
namespace Trainex
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;
    using UnityEditor;
    using UnityEditor.Build;
    using UnityEditor.Build.Reporting;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.Rendering;

    // TRAINEX_WEB_VISIBILITY_V2: invoked by the existing Build website action.
    // Only modifies the temporary player scene. No source asset writes.
    public sealed class TrainexDistantSceneryBuild : IProcessSceneWithReport
    {
        public int callbackOrder => 1000;
        const string ScenePath = "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity";
        const string ModelPath = "Assets/TRAINEX/Models/TRAINEX_Cabin.glb";
        const string GridPath = "Assets/TRAINEX/Resources/TrainexCabBMovementGrid.bytes";
        [Serializable] sealed class Route { public Vector3[] points; }
        sealed class Proof
        {
            public readonly string path;
            public readonly bool exterior;
            public readonly int vertices, indices, submeshes;
            public readonly Vector3 localMin, localMax, proofMin, proofMax;
            public readonly float[] matrix;
            public Proof(string p, bool e, int v, int i, int s, Vector3 l, Vector3 h, Vector3 pl, Vector3 ph, float[] m)
            { path=p; exterior=e; vertices=v; indices=i; submeshes=s; localMin=l; localMax=h; proofMin=pl; proofMax=ph; matrix=m; }
        }
        // These records were generated from the exact archived GLB, not names alone.
        // Every target's expanded AABB was projected from the union of 265 occupied
        // movement-grid boxes. Each projected convex hull was covered by one opaque
        // Cab_Shell_B plane (rear bulkhead or underside), eroded inward by 1 mm.
        // No glazing, generated cabinet, door or desk geometry is an occluder.
        static readonly Proof Shell = new Proof("Cab_Shell_B", false, 105028, 215112, 3, new Vector3(-9.14840317f,1f,-1.46000004f), new Vector3(-5.96999884f,3.8900001f,1.46000004f), new Vector3(0f,0f,0f), new Vector3(0f,0f,0f), new float[]{1f,0f,0f,0f,0f,1f,0f,0f,0f,0f,1f,0f});
        static readonly Proof Cavity = new Proof("CUT_Cab_Shell_B_Cavity", false, 13664, 78828, 1, new Vector3(-9.08817482f,1.60000002f,-1.4000001f), new Vector3(-6.09999943f,3.77999997f,1.4000001f), new Vector3(0f,0f,0f), new Vector3(0f,0f,0f), new float[]{1f,0f,0f,0f,0f,1f,0f,0f,0f,0f,1f,0f});
        static readonly Proof[] Candidates = {
            new Proof("PAN_A1_Base", true, 5920, 17172, 3, new Vector3(-0.519999981f,-0.419999987f,-0.649999976f), new Vector3(0.519999981f,0.0650000051f,0.649999976f), new Vector3(4.8980001f,3.65799994f,-0.651999976f), new Vector3(5.94200006f,4.14699993f,0.651999976f), new float[]{1f,0f,0f,5.42000008f,0f,1f,0f,4.07999992f,0f,0f,1f,0f}),
            new Proof("PAN_A2_Base", true, 5920, 17172, 3, new Vector3(-0.519999981f,-0.419999987f,-0.649999976f), new Vector3(0.519999981f,0.0650000051f,0.649999976f), new Vector3(3.31799988f,3.65799994f,-0.652000022f), new Vector3(4.36199995f,4.14699993f,0.652000022f), new float[]{-1f,0f,-8.74227766e-08f,3.83999991f,0f,1f,0f,4.07999992f,8.74227766e-08f,0f,-1f,0f}),
            new Proof("FrontEnd_A_Skirt", true, 992, 2856, 2, new Vector3(6.94999981f,0.782999992f,-1.43480003f), new Vector3(8.39999962f,1f,1.43480003f), new Vector3(6.94799981f,0.780999992f,-1.43680003f), new Vector3(8.40199962f,1.002f,1.43680003f), new float[]{1f,0f,0f,0f,0f,1f,0f,0f,0f,0f,1f,0f}),
            new Proof("DEC_AL_Warn", true, 325, 1728, 1, new Vector3(-0.0549998321f,-0.0292053353f,-0.0494141541f), new Vector3(0.0549998321f,-0.0292053353f,0.0494141541f), new Vector3(5.74300036f,3.06858669f,1.45880016f), new Vector3(5.85700002f,3.17141499f,1.46280016f), new float[]{1f,0f,0f,5.80000019f,0f,0f,-1f,3.12000084f,0f,1f,0f,1.49000549f}),
            new Proof("DEC_AR_Warn", true, 325, 1728, 1, new Vector3(-0.0549998321f,-0.0292054545f,-0.0494141541f), new Vector3(0.0549998321f,-0.0292054545f,0.0494141541f), new Vector3(5.74300036f,3.06858668f,-1.46280004f), new Vector3(5.85700002f,3.171415f,-1.45880004f), new float[]{-1f,4.37113912e-08f,4.37113912e-08f,5.80000019f,-4.37113912e-08f,0f,-1f,3.12000084f,-4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("DEC_L_CMR", true, 325, 1728, 1, new Vector3(-0.217499971f,-0.0292053353f,-0.0355000496f), new Vector3(0.217500091f,-0.0292053353f,0.0355000496f), new Vector3(2.4275001f,1.16399989f,1.45880016f), new Vector3(2.86650016f,1.23899999f,1.46280016f), new float[]{1f,0f,0f,2.64700007f,0f,0f,-1f,1.20149994f,0f,1f,0f,1.49000549f}),
            new Proof("DEC_L_KE", true, 325, 1728, 1, new Vector3(-0.321500063f,-0.0292053353f,-0.0444999933f), new Vector3(0.321500063f,-0.0292053353f,0.0444999933f), new Vector3(2.89049992f,1.16899988f,1.45880016f), new Vector3(3.53750005f,1.26199987f,1.46280016f), new float[]{1f,0f,0f,3.21399999f,0f,0f,-1f,1.21549988f,0f,1f,0f,1.49000549f}),
            new Proof("DEC_L_Brakes", true, 325, 1728, 1, new Vector3(-0.54550004f,-0.0292053353f,-0.0505000353f), new Vector3(0.545499802f,-0.0292053353f,0.0505000353f), new Vector3(3.50950012f,1.16350148f,1.45880016f), new Vector3(4.60449996f,1.26850155f,1.46280016f), new float[]{1f,0f,0f,4.05700016f,0f,0f,-1f,1.21600151f,0f,1f,0f,1.49000549f}),
            new Proof("DEC_L_BrakeTable", true, 325, 1728, 1, new Vector3(-0.320000172f,-0.0292054545f,-0.200000048f), new Vector3(0.319999695f,-0.0292053353f,0.200000048f), new Vector3(5.28799996f,1.05600128f,1.45880004f), new Vector3(5.93199983f,1.46000138f,1.46280016f), new float[]{1f,0f,0f,5.61000013f,0f,0f,-1f,1.25800133f,0f,1f,0f,1.49000549f}),
            new Proof("DEC_L_Plate", true, 325, 1728, 1, new Vector3(-0.117499836f,-0.0292022359f,-0.0225000363f), new Vector3(0.117499836f,-0.0292022359f,0.0225000363f), new Vector3(6.02550015f,1.25100121f,1.46479996f), new Vector3(6.26449982f,1.30000129f,1.46879996f), new float[]{1f,0f,0f,6.14499998f,0f,0f,-1f,1.27550125f,0f,1f,0f,1.4960022f}),
            new Proof("DEC_AL_LblLock", true, 325, 1728, 1, new Vector3(-0.0250000022f,-1.16415322e-10f,-0.0375000015f), new Vector3(0.0250000022f,1.16415322e-10f,0.0375000015f), new Vector3(7.63221896f,1.23050046f,1.42802838f), new Vector3(7.68608987f,1.30950046f,1.43561908f), new float[]{0.997418034f,0.0718140981f,0f,7.65915442f,0f,0f,-1f,1.27000046f,-0.0718140981f,0.997418034f,0f,1.43182373f}),
            new Proof("DEC_AL_LblRear", true, 325, 1728, 1, new Vector3(-0.0350000001f,0f,-0.0274999999f), new Vector3(0.0350000001f,0f,0.0274999999f), new Vector3(6.17599982f,1.08250142f,1.48800549f), new Vector3(6.24999982f,1.14150142f,1.49200549f), new float[]{1f,0f,0f,6.21299982f,0f,0f,-1f,1.11200142f,0f,1f,0f,1.49000549f}),
            new Proof("DEC_R_Dim1898", true, 325, 1728, 1, new Vector3(-0.168500185f,-0.0292053353f,-0.0225000363f), new Vector3(0.168500185f,-0.0292053353f,0.0225000363f), new Vector3(4.93649969f,1.18000015f,-1.46280017f), new Vector3(5.27750006f,1.22900024f,-1.45880015f), new float[]{-1f,4.37113912e-08f,4.37113912e-08f,5.10699987f,-4.37113912e-08f,0f,-1f,1.2045002f,-4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("DEC_R_Dim950", true, 325, 1728, 1, new Vector3(-0.146499649f,-0.0292054545f,-0.0199999809f), new Vector3(0.146500334f,-0.0292054545f,0.0199999809f), new Vector3(4.27449952f,1.17700132f,-1.46280005f), new Vector3(4.57149951f,1.2210013f,-1.45880003f), new float[]{-1f,4.37113912e-08f,4.37113912e-08f,4.42299986f,-4.37113912e-08f,0f,-1f,1.19900131f,-4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("DEC_R_DK", true, 325, 1728, 1, new Vector3(-0.491999984f,-0.0292054545f,-0.07099998f), new Vector3(0.491999984f,-0.0292053353f,0.07099998f), new Vector3(2.59899995f,1.17399974f,-1.46280018f), new Vector3(3.58699992f,1.31999974f,-1.45880002f), new float[]{-1f,4.37113912e-08f,4.37113912e-08f,3.09299994f,-4.37113912e-08f,0f,-1f,1.24699974f,-4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("DEC_R_Jack1", true, 325, 1728, 1, new Vector3(-0.0170001928f,-0.0292053353f,-0.0199999809f), new Vector3(0.016999729f,-0.0292053353f,0.0199999809f), new Vector3(5.28100046f,1.06800017f,-1.46280016f), new Vector3(5.31900038f,1.11200013f,-1.45880016f), new float[]{-1f,4.37113912e-08f,4.37113912e-08f,5.30000019f,-4.37113912e-08f,0f,-1f,1.09000015f,-4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("DEC_R_Jack2", true, 325, 1728, 1, new Vector3(-0.016999729f,-0.0292053353f,-0.0199999809f), new Vector3(0.0169999618f,-0.0292053353f,0.0199999809f), new Vector3(4.68099985f,1.06800017f,-1.46280016f), new Vector3(4.71899954f,1.11200013f,-1.45880016f), new float[]{-1f,4.37113912e-08f,4.37113912e-08f,4.69999981f,-4.37113912e-08f,0f,-1f,1.09000015f,-4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("DEC_R_Jack3", true, 325, 1728, 1, new Vector3(-0.0169999618f,-0.0292053353f,-0.0199999809f), new Vector3(0.0170001928f,-0.0292053353f,0.0199999809f), new Vector3(3.44099984f,1.06800017f,-1.46280016f), new Vector3(3.479f,1.11200013f,-1.45880016f), new float[]{-1f,4.37113912e-08f,4.37113912e-08f,3.46000004f,-4.37113912e-08f,0f,-1f,1.09000015f,-4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("DEC_AR_Pic250", true, 325, 1728, 1, new Vector3(-0.0984999985f,-0.0291942488f,-0.0719999969f), new Vector3(0.0984999985f,4.65661287e-10f,0.0720000267f), new Vector3(7.62031211f,0.894000385f,-1.41831441f), new Vector3(7.82290002f,1.04200041f,-1.37104816f), new float[]{-0.997418035f,0.0718140876f,0f,7.72265434f,0f,0f,-1f,0.968000412f,-0.0718140876f,-0.997418035f,0f,-1.40924072f}),
            new Proof("DEC_AR_R80", true, 325, 1728, 1, new Vector3(-0.138000011f,-0.0292005669f,-0.0502500013f), new Vector3(0.138000011f,4.65661287e-10f,0.0502500534f), new Vector3(7.26141366f,0.937499855f,-1.44416132f), new Vector3(7.54279807f,1.04199991f,-1.39121546f), new float[]{-0.997418035f,0.0718140876f,0f,7.40315437f,0f,0f,-1f,0.989749908f,-0.0718140876f,-0.997418035f,0f,-1.43225098f}),
            new Proof("DEC_AR_LblLock", true, 325, 1728, 1, new Vector3(-0.0250000022f,-1.16415322e-10f,-0.0375000015f), new Vector3(0.0250000022f,1.16415322e-10f,0.0375000015f), new Vector3(7.28521884f,1.23050046f,-1.46059772f), new Vector3(7.33908975f,1.30950046f,-1.45300702f), new float[]{-0.997418035f,0.0718140876f,0f,7.31215429f,0f,0f,-1f,1.27000046f,-0.0718140876f,-0.997418035f,0f,-1.45680237f}),
            new Proof("DEC_AR_LblFoot", true, 325, 1728, 1, new Vector3(-0.0175000019f,-1.16415322e-10f,-0.0399999991f), new Vector3(0.0175000019f,1.16415322e-10f,0.0399999991f), new Vector3(7.04269948f,1.04300099f,-1.47806449f), new Vector3(7.08160911f,1.12700099f,-1.47155099f), new float[]{-0.997418035f,0.0718140876f,0f,7.06215429f,0f,0f,-1f,1.08500099f,-0.0718140876f,-0.997418035f,0f,-1.47480774f}),
            new Proof("DEC_AR_LblRear", true, 325, 1728, 1, new Vector3(-0.0350000001f,0f,-0.0175000001f), new Vector3(0.0350000001f,0f,0.0175000001f), new Vector3(6.24300021f,1.04250027f,-1.49200549f), new Vector3(6.31700021f,1.08150028f,-1.48800549f), new float[]{-1f,-4.37113912e-08f,-4.37113912e-08f,6.28000021f,4.37113912e-08f,0f,-1f,1.06200027f,4.37113912e-08f,-1f,0f,-1.49000549f}),
            new Proof("Front_Components/Control_Handle/TRAiNEX_Handle_Root/22_L_Front_Fastener_Steel_Washer", false, 3552, 4608, 1, new Vector3(-0.0211699996f,-0.0130799999f,-0.0374700017f), new Vector3(-0.0142299999f,-0.0124399997f,-0.0305300001f), new Vector3(-8.14190522f,-0.395030808f,-0.3320777f), new Vector3(-8.13524814f,-0.378879083f,-0.319015798f), new float[]{-0.0781973074f,1.00270084f,0.212199718f,-8.11995152f,-0.0429997928f,-0.127998109f,1.69616487f,-0.33167969f,1.22732605f,0.0594011782f,0.0729457219f,-0.300584965f}),
            new Proof("Front_Components/Control_Handle/TRAiNEX_Handle_Root/23_L_Front_Fastener_Socket_Head", false, 294, 576, 1, new Vector3(-0.0203499999f,-0.0128100002f,-0.0366499983f), new Vector3(-0.0150499996f,-0.0126299998f,-0.0313500017f), new Vector3(-8.14139637f,-0.393580367f,-0.330995439f), new Vector3(-8.13567678f,-0.380339761f,-0.320093306f), new float[]{-0.0781973074f,1.00270084f,0.212199718f,-8.11995152f,-0.0429997928f,-0.127998109f,1.69616487f,-0.33167969f,1.22732605f,0.0594011782f,0.0729457219f,-0.300584965f}),
            new Proof("Front_Components/EMERGENCY_Brake_SButton/Mounting_Screw_4_Cross_Slot_Vertical", false, 24, 36, 1, new Vector3(0.0278600007f,-0.0294499993f,0.00162500003f), new Vector3(0.0283400007f,-0.0267500002f,0.00175499998f), new Vector3(-8.387317f,-0.317306879f,0.0336772798f), new Vector3(-8.38307993f,-0.31278998f,0.0403808861f), new float[]{0.226628173f,-0.000617314943f,0.973981155f,-8.39323009f,-0.973955812f,-0.00738530169f,0.226617595f,-0.288270781f,0.00705325024f,-0.999972538f,-0.0022749549f,0.00873550322f}),
            new Proof("Front_Components/Vigilance_Button/17_REAR_CROSS_RIB_+4.9", false, 24, 36, 1, new Vector3(-0.0108000003f,-0.00107500004f,-0.000549999997f), new Vector3(0.0108000003f,0.00107500004f,0.000549999997f), new Vector3(-7.80168976f,-0.472384903f,-0.215660599f), new Vector3(-7.76169922f,-0.460299667f,-0.208056115f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.78169449f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.466342285f,0.0142130932f,-1.53282843f,0.00172688681f,-0.211858357f}),
            new Proof("Front_Components/Vigilance_Button/19_TERMINAL_1_INSULATOR", false, 24, 36, 1, new Vector3(-0.00232500024f,-0.00249999994f,-0.000359999947f), new Vector3(0.00232500001f,0.00250000018f,0.000359999947f), new Vector3(-7.79642231f,-0.46775735f,-0.207525688f), new Vector3(-7.78451993f,-0.461531958f,-0.195794211f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.79047112f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.464644654f,0.0142130932f,-1.53282843f,0.00172688681f,-0.20165995f}),
            new Proof("Front_Components/Vigilance_Button/20_TERMINAL_1_NICKEL_SQUARE", false, 24, 36, 1, new Vector3(-0.00177500013f,-0.00177500001f,-0.000200000577f), new Vector3(0.00177500013f,0.00177500001f,0.000200000606f), new Vector3(-7.79557311f,-0.467941349f,-0.206417997f), new Vector3(-7.78557294f,-0.462392498f,-0.196925309f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.79057303f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.465166923f,0.0142130932f,-1.53282843f,0.00172688681f,-0.201671653f}),
            new Proof("Front_Components/Vigilance_Button/21_TERMINAL_1_SCREW_SOCKET", false, 218, 432, 1, new Vector3(-0.000969999935f,-0.000969999877f,-2.7500093e-05f), new Vector3(0.000969999935f,0.000970000052f,2.7500093e-05f), new Vector3(-7.79424732f,-0.467766232f,-0.205172322f), new Vector3(-7.78700039f,-0.463083858f,-0.198170966f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.79062385f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.465425045f,0.0142130932f,-1.53282843f,0.00172688681f,-0.201671644f}),
            new Proof("Front_Components/Vigilance_Button/21_TERMINAL_2_SCREW_SOCKET", false, 218, 432, 1, new Vector3(-0.000969999994f,-0.000969999935f,-2.7500093e-05f), new Vector3(0.000969999877f,0.000969999994f,2.7500093e-05f), new Vector3(-7.77687064f,-0.471161481f,-0.205020288f), new Vector3(-7.76962371f,-0.466479107f,-0.198018933f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.77324718f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.468820294f,0.0142130932f,-1.53282843f,0.00172688681f,-0.20151961f}),
            new Proof("Front_Components/Vigilance_Button/22_TERMINAL_1_SCREW_CORE", false, 218, 432, 1, new Vector3(-0.000580000167f,-0.000579999993f,-3.35006043e-05f), new Vector3(0.000579999818f,0.000579999993f,3.35006043e-05f), new Vector3(-7.79360759f,-0.467697755f,-0.204568991f), new Vector3(-7.78765945f,-0.46325553f,-0.198774307f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.79063352f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.465476642f,0.0142130932f,-1.53282843f,0.00172688681f,-0.201671649f}),
            new Proof("Front_Components/Vigilance_Button/22_TERMINAL_2_SCREW_CORE", false, 220, 432, 1, new Vector3(-0.000579999818f,-0.000579999993f,-3.35006043e-05f), new Vector3(0.000580000167f,0.000579999993f,3.35006043e-05f), new Vector3(-7.77623015f,-0.471091168f,-0.204416939f), new Vector3(-7.77028201f,-0.466648943f,-0.198622256f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.77325608f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.468870056f,0.0142130932f,-1.53282843f,0.00172688681f,-0.201519598f}),
            new Proof("Front_Components/Vigilance_Button/23_TERMINAL_1_SCREW_SHADE", false, 218, 432, 1, new Vector3(-0.000210000173f,-0.000209999926f,-3.39997932e-05f), new Vector3(0.000209999766f,0.000210000013f,3.39997932e-05f), new Vector3(-7.79299943f,-0.467622304f,-0.203996586f), new Vector3(-7.7882855f,-0.463418327f,-0.199346711f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.79064246f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.465520316f,0.0142130932f,-1.53282843f,0.00172688681f,-0.201671648f}),
            new Proof("Front_Components/Vigilance_Button/23_TERMINAL_2_SCREW_SHADE", false, 222, 432, 1, new Vector3(-0.000209999795f,-0.000209999926f,-3.39997932e-05f), new Vector3(0.000210000144f,0.000210000013f,3.39997932e-05f), new Vector3(-7.77562314f,-0.471017476f,-0.203844544f), new Vector3(-7.77090922f,-0.466813499f,-0.199194669f), new float[]{1.65494369f,0.0131772621f,0.195841594f,-7.77326618f,-0.323244177f,6.61835399e-05f,1.0027446f,-0.468915487f,0.0142130932f,-1.53282843f,0.00172688681f,-0.201519606f}),
            new Proof("Front_Components/Voice_Level_Indicator/Back_Cover_Screw_0_1", false, 34, 192, 1, new Vector3(-0.00150000025f,-8.99992883e-05f,-0.00149999873f), new Vector3(0.00150000025f,8.99992883e-05f,0.0014999999f), new Vector3(-8.517069f,-0.352179495f,0.14946053f), new Vector3(-8.51185196f,-0.344528331f,0.156831144f), new float[]{-0.053172386f,-0.982969961f,0.29353162f,-8.51446048f,-0.0189241404f,-0.228529429f,-1.18441925f,-0.348353912f,-1.10959678f,0.0498246945f,0.010951619f,0.153145837f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/REAR_BlankCover_Screw_-86_-10_Cross_Slot_H", false, 24, 36, 1, new Vector3(-0.0869750008f,0.0508849993f,-0.0102249999f), new Vector3(-0.0850249976f,0.0509949997f,-0.00977499969f), new Vector3(-7.81608391f,-0.535801741f,1.10438694f), new Vector3(-7.81159557f,-0.531672299f,1.1103451f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076222f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482794751f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02106511f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/REAR_BlankCover_Screw_-86_-10_Cross_Slot_V", false, 24, 36, 1, new Vector3(-0.086225003f,0.0508700013f,-0.0109224999f), new Vector3(-0.0857750028f,0.0509699993f,-0.00907749962f), new Vector3(-7.81676665f,-0.535795055f,1.10512407f), new Vector3(-7.81091164f,-0.531639005f,1.10960787f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076222f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482794751f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02106511f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/REAR_BlankCover_Screw_-86_-10_Head", false, 122, 240, 1, new Vector3(-0.0874999985f,0.0510249995f,-0.0115f), new Vector3(-0.0844999999f,0.0521750003f,-0.00850000046f), new Vector3(-7.81740269f,-0.537020659f,1.10383917f), new Vector3(-7.81031597f,-0.531772796f,1.11089632f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076222f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482794751f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02106511f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/REAR_TERMINALS_SW02/REAR_SW02_BottomModuleScrew_1", false, 86, 168, 1, new Vector3(-0.0342000015f,0.0516499989f,-0.011164899f), new Vector3(-0.0313999988f,0.0525499992f,-0.00843510125f), new Vector3(-7.81651213f,-0.537550776f,1.05074116f), new Vector3(-7.8097065f,-0.532561441f,1.05759277f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076201f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482792362f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02105765f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/REAR_TERMINALS_SW04/REAR_SW04_BottomModuleScrew_1", false, 86, 168, 1, new Vector3(0.0177999996f,0.0516499989f,-0.011164899f), new Vector3(0.0206000004f,0.0525499992f,-0.00843510125f), new Vector3(-7.81556935f,-0.537714908f,0.99874997f), new Vector3(-7.80876372f,-0.532725573f,1.00560158f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076201f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482792362f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02105765f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/SW04_ELEC_BRK/SW04_ELEC_BRK_ContactWhiteTip_1", false, 24, 36, 1, new Vector3(0.0192249995f,-0.0140500003f,-0.0046000001f), new Vector3(0.020575f,-0.0135500003f,-0.00139999995f), new Vector3(-7.82061205f,-0.471449642f,0.998474865f), new Vector3(-7.81337466f,-0.466850772f,1.00388424f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076201f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482792362f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02105765f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/SW04_ELEC_BRK/SW04_ELEC_BRK_ContactWhiteTip_2", false, 24, 36, 1, new Vector3(0.0314249992f,-0.0140500003f,-0.0046000001f), new Vector3(0.0327749997f,-0.0135500003f,-0.00139999995f), new Vector3(-7.82039086f,-0.47148815f,0.986276932f), new Vector3(-7.81315347f,-0.46688928f,0.991686303f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076201f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482792362f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02105765f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/SW04_ELEC_BRK/SW04_ELEC_BRK_Rivet_1", false, 74, 144, 1, new Vector3(0.0188500006f,-0.0136000002f,0.0152500002f), new Vector3(0.0209500007f,-0.0122999996f,0.0173499994f), new Vector3(-7.83939461f,-0.472112025f,0.997759556f), new Vector3(-7.83321921f,-0.46674374f,1.00390086f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076201f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482792362f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02105765f}),
            new Proof("Left_Components/Auxiliary_Switch_Bank/NSCR_Right_Auxiliary_Switch_Bank/SW04_ELEC_BRK/SW04_ELEC_BRK_Rivet_2", false, 74, 144, 1, new Vector3(0.0310500003f,-0.0136000002f,0.0152500002f), new Vector3(0.0331499986f,-0.0122999996f,0.0173499994f), new Vector3(-7.83917342f,-0.472150533f,0.985561625f), new Vector3(-7.83299802f,-0.466782248f,0.991702923f), new float[]{0.0181303179f,-0.029687064f,-0.999394802f,-7.82076201f,-0.00315638909f,-0.999555816f,0.029634586f,-0.482792362f,-0.99983065f,0.00261719438f,-0.0182159686f,1.02105765f}),
            new Proof("Right_Components/04_Defog_Switch/Rear/screw_cross_h_0", false, 24, 36, 1, new Vector3(-0.000850000011f,0.0152799999f,-0.038152501f), new Vector3(0.000850000011f,0.0155199999f,-0.0380874984f), new Vector3(-7.88393108f,-0.481469276f,-0.678157448f), new Vector3(-7.87927175f,-0.477363776f,-0.670530711f), new float[]{-0.0112900357f,-2.65678024f,0.038643735f,-7.8392139f,0.00842579324f,0.0989046695f,1.03747922f,-0.44139095f,-2.13118332f,0.0144654352f,0.00389703513f,-0.674418292f}),
            new Proof("Right_Components/04_Defog_Switch/Rear/screw_cross_v_0", false, 24, 36, 1, new Vector3(-0.000119999997f,0.0145500004f,-0.038152501f), new Vector3(0.000119999997f,0.0162499994f,-0.0380874984f), new Vector3(-7.88586229f,-0.481535325f,-0.676612243f), new Vector3(-7.87734054f,-0.477297727f,-0.672075915f), new float[]{-0.0112900357f,-2.65678024f,0.038643735f,-7.8392139f,0.00842579324f,0.0989046695f,1.03747922f,-0.44139095f,-2.13118332f,0.0144654352f,0.00389703513f,-0.674418292f}),
            new Proof("Right_Components/Passenger_Emergency_Intercom_Telephone/PANEL_STATIC | screw 3 slotted horizontal", false, 24, 36, 1, new Vector3(-0.0445000008f,-0.00499999989f,-0.123319998f), new Vector3(-0.0414999984f,-0.00484000007f,-0.122680001f), new Vector3(-7.6492444f,-0.83475181f,-0.528667237f), new Vector3(-7.64496784f,-0.830105179f,-0.521662853f), new float[]{-0.0357108201f,-0.99925079f,0.0149196338f,-7.65172288f,0.00144151842f,0.0148776357f,0.999888283f,-0.709307052f,-0.999361126f,0.0357283375f,0.000909145854f,-0.567849965f}),
            new Proof("Right_Components/Passenger_Emergency_Intercom_Telephone/PANEL_STATIC | screw 3 slotted vertical", false, 24, 36, 1, new Vector3(-0.0433200002f,-0.00498999981f,-0.124499999f), new Vector3(-0.042679999f,-0.00482999999f,-0.1215f), new Vector3(-7.64922986f,-0.835929829f,-0.527488706f), new Vector3(-7.64500236f,-0.828926862f,-0.52284067f), new float[]{-0.0357108201f,-0.99925079f,0.0149196338f,-7.65172288f,0.00144151842f,0.0148776357f,0.999888283f,-0.709307052f,-0.999361126f,0.0357283375f,0.000909145854f,-0.567849965f}),
            new Proof("Right_Components/Vigilance_Button.001/18_REAR_CORNER_RECESS_+11.1_-11.002", false, 218, 432, 1, new Vector3(-0.000910000177f,-0.000909999711f,-7.00000674e-05f), new Vector3(0.000909999711f,0.000910000177f,7.00000674e-05f), new Vector3(-7.94031554f,-0.468827358f,-0.730177416f), new Vector3(-7.93323615f,-0.464636817f,-0.723377874f), new float[]{1.6861016f,0.00476786391f,0.0143544455f,-7.93677585f,-0.023699972f,0.0024088024f,1.02158962f,-0.466732088f,0.00520721427f,-1.53287612f,0.00165000129f,-0.726777645f}),
            new Proof("Right_Components/Vigilance_Button.001/24_Right_REAR_GROOVE_-7.001", false, 24, 36, 1, new Vector3(-7.00000819e-05f,-0.00132500008f,-0.000315000303f), new Vector3(7.00000528e-05f,0.00132500008f,0.000315000303f), new Vector3(-7.9349233f,-0.465367497f,-0.736142535f), new Vector3(-7.93066557f,-0.460714194f,-0.728078644f), new float[]{1.6861016f,0.00476786391f,0.0143544455f,-7.93279444f,-0.023699972f,0.0024088024f,1.02158962f,-0.463040846f,0.00520721427f,-1.53287612f,0.00165000129f,-0.732110589f})
        };
        static string Sha(byte[] bytes)
        {
            using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        static bool FileMatches(string path,string hash,bool text=false)
        {
            if(!File.Exists(path)) {Debug.LogWarning("TRAINEX visibility guard: missing "+path);return false;}
            string actual;
            if(text) actual=Sha(Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n","\n")));
            else using(var stream=File.OpenRead(path)) using(var h=SHA256.Create())
                actual=BitConverter.ToString(h.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
            if(actual!=hash)Debug.LogWarning("TRAINEX visibility guard: changed "+path);
            return actual==hash;
        }
        static bool CalibratedSource()
        {
            return FileMatches(ModelPath,"2d91035f5eed0f6f69fe274c28fcd7e43f561bb3cffaf290d81ce6fe4195ec93") &&
                FileMatches(GridPath,"60f74f2ceb5364b04a9c825d9581741c8fd06b8ed67d1eac9c73b2d6b153601a") &&
                FileMatches("Assets/TRAINEX/Camera/Runtime/TrainexFlyCamera.cs","a0ad048d02311b703acdc9c8f5101bf673cec898656e959d6ef13e86d8d8ae6e",true) &&
                FileMatches("Assets/TRAINEX/Scene/Cabin/Runtime/TrainexCabinRuntime.cs","7b98e5d64ad50bcd2c562e33d0aee6ee8b79728ea66de7b216ff433338e48617",true) &&
                FileMatches("Assets/TRAINEX/Scene/Cabin/Runtime/TrainexClickableControl.cs","4e48ffce00d87a4a6b20b73f480f8cb5a6463fa7b70c5c30ef1c7995d2579a66",true) &&
                FileMatches("Assets/TRAINEX/Scene/Cabin/Runtime/TrainexMasterHandleDrag.cs","2a78c028ed430e4f72617d15146f54c4855f1fee03bde0cb5b62ce7db6f3ed1c",true);
        }
        static bool Finite(Vector3 p) => !(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||float.IsInfinity(p.x)||float.IsInfinity(p.y)||float.IsInfinity(p.z));
        static string Relative(Transform t,Transform root)
        {
            var parts=new List<string>();
            while(t && t!=root) {parts.Add(t.name);t=t.parent;}
            if(t!=root)return null;parts.Reverse();return string.Join("/",parts);
        }
        static MeshFilter UniqueAt(Transform root,string path)
        {
            MeshFilter result=null;
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
                if(Relative(f.transform,root)==path) {if(result)return null;result=f;}
            return result;
        }
        static bool SourceMeshMatches(MeshFilter live,Proof p,MeshFilter[] imported,Transform assetRoot)
        {
            if(!live || !live.sharedMesh || AssetDatabase.GetAssetPath(live.sharedMesh)!=ModelPath)return false;
            // Resolve the exact imported source mesh, even if the player-scene
            // prefab connection has already been stripped by Unity.
            int matches=0;
            foreach(var f in imported)
            {
                var rel=Relative(f.transform,assetRoot);
                if(rel!=null && (rel==p.path || rel.EndsWith("/"+p.path,StringComparison.Ordinal)))
                {if(f.sharedMesh!=live.sharedMesh)return false;matches++;}
            }
            return matches==1;
        }
        static Vector3 Mirror(Vector3 v,float sign) => new Vector3(v.x*sign,v.y,v.z);
        static bool MatchGeometry(MeshFilter f,Proof p,Transform cavity,float sign,MeshFilter[] imported,Transform assetRoot,bool checkProofBounds)
        {
            if(!SourceMeshMatches(f,p,imported,assetRoot))return false;
            var mesh=f.sharedMesh;
            if(mesh.vertexCount!=p.vertices || mesh.subMeshCount!=p.submeshes)return false;
            long indices=0;
            for(int i=0;i<mesh.subMeshCount;i++) {if(mesh.GetTopology(i)!=MeshTopology.Triangles)return false;indices+=mesh.GetIndexCount(i);}
            if(indices!=p.indices)return false;
            var b=mesh.bounds;
            var l=Vector3.Min(Mirror(b.min,sign),Mirror(b.max,sign));
            var h=Vector3.Max(Mirror(b.min,sign),Mirror(b.max,sign));
            if((l-p.localMin).sqrMagnitude>0.00000016f || (h-p.localMax).sqrMagnitude>0.00000016f)return false;
            var m=cavity.worldToLocalMatrix*f.transform.localToWorldMatrix;
            for(int r=0;r<3;r++) for(int c=0;c<4;c++)
            {
                float a=m[r,c]*(r==0?sign:1f)*(c==0?sign:1f);
                if(float.IsNaN(a)||float.IsInfinity(a)||Mathf.Abs(a-p.matrix[r*4+c])>(c==3?.00018f:.000045f))return false;
            }
            if(!checkProofBounds)return true;
            for(int i=0;i<8;i++)
            {
                var v=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                v=Mirror(m.MultiplyPoint3x4(v),sign);
                if(!Finite(v) || v.x<p.proofMin.x || v.y<p.proofMin.y || v.z<p.proofMin.z || v.x>p.proofMax.x || v.y>p.proofMax.y || v.z>p.proofMax.z)return false;
            }
            return true;
        }
        static bool OpaqueShell(MeshRenderer r)
        {
            if(!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || r.shadowCastingMode==ShadowCastingMode.ShadowsOnly)return false;
            var mats=r.sharedMaterials;
            if(mats.Length!=Shell.submeshes)return false;
            foreach(var m in mats)
            {
                if(!m || !m.shader || m.renderQueue>2500 || m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHABLEND_ON") || m.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON") || m.GetTag("RenderType",false,"").IndexOf("Transparent",StringComparison.OrdinalIgnoreCase)>=0)return false;
                if(m.name.IndexOf("Glass",StringComparison.OrdinalIgnoreCase)>=0 || m.name.IndexOf("Window",StringComparison.OrdinalIgnoreCase)>=0)return false;
                if((m.HasProperty("_Surface") && m.GetFloat("_Surface")>.01f) || (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip")>.01f) || (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor").a<.99f) || (m.HasProperty("_Color") && m.GetColor("_Color").a<.99f))return false;
                if((m.HasProperty("_Cull") && Mathf.RoundToInt(m.GetFloat("_Cull"))==(int)CullMode.Front) || (m.HasProperty("_CullMode") && Mathf.RoundToInt(m.GetFloat("_CullMode"))==(int)CullMode.Front))return false;
            }
            return true;
        }
        static bool InGrid(Vector3 v,byte[] data)
        {
            if(!Finite(v))return false;
            var g=(v-new Vector3(-9.08f,1.60f,-1.40f))/.04f;
            int x=Mathf.RoundToInt(g.x),y=Mathf.RoundToInt(g.y),z=Mathf.RoundToInt(g.z);
            return x>=0 && x<76 && y>=0 && y<55 && z>=0 && z<71 && data.Length==76*55*71 && data[(x*55+y)*71+z]!=0;
        }
        static bool Protected(MeshFilter f,TrainexCabinRuntime cab,HashSet<UnityEngine.Object> referenced,TrainexClickableControl[] buttons)
        {
            var t=f.transform;
            // Never clear the geometry of colliders, active control references,
            // moving assemblies, cameras, animated transforms or components that
            // may access their own mesh. Keep the entire original hierarchy.
            foreach(var c in f.GetComponents<Component>())
                if(!c || (!(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer)))return true;
            if(t.childCount!=0 || referenced.Contains(f) || referenced.Contains(f.GetComponent<MeshRenderer>()) || referenced.Contains(f.sharedMesh))return true;
            if(cab.masterReference && (t==cab.masterReference || t.IsChildOf(cab.masterReference)))return true;
            if(cab.masterParts!=null) foreach(var part in cab.masterParts) if(part && (t==part || t.IsChildOf(part)))return true;
            foreach(var b in buttons) if(b && b.movingCap && (t==b.movingCap || t.IsChildOf(b.movingCap)))return true;
            for(var a=t;a && a!=cab.sourceModelRoot;a=a.parent)
                if(a.GetComponent<Animator>() || a.GetComponent<Animation>() || a.GetComponent<Rigidbody>() || a.GetComponent<Joint>())return true;
            return false;
        }
        static HashSet<UnityEngine.Object> SceneReferences(Scene scene, bool ignoreLodGroups=false)
        {
            var refs=new HashSet<UnityEngine.Object>();
            foreach(var root in scene.GetRootGameObjects()) foreach(var c in root.GetComponentsInChildren<Component>(true))
            {
                if(!c || c is Transform || c is MeshFilter || c is MeshRenderer || (ignoreLodGroups && c is LODGroup))continue;
                // Colliders, TMS and custom scripts may directly reference meshes.
                using(var so=new SerializedObject(c))
                {
                    var it=so.GetIterator();
                    while(it.Next(true)) if(it.propertyType==SerializedPropertyType.ObjectReference)
                    {
                        var obj=it.objectReferenceValue;
                        if(obj is Mesh || obj is MeshFilter || obj is Renderer)refs.Add(obj);
                    }
                }
            }
            return refs;
        }
        static void StripCabin(Scene scene,TrainexCabinRuntime cab)
        {
            if(!CalibratedSource()) {Debug.LogWarning("TRAINEX visibility build: source model, movement grid or runtime changed; keeping all train geometry. Foliage optimization still runs.");return;}
            var cam=cab.driverCamera;var fly=cam.GetComponent<TrainexFlyCamera>();
            if(!fly || !fly.enabled || !cam.enabled || cam.orthographic || cam.nearClipPlane>.061f || cam.fieldOfView>60f || !cam.gameObject.activeInHierarchy)
            {Debug.LogWarning("TRAINEX visibility build: unverified camera settings; train geometry retained.");return;}
            foreach(var root in scene.GetRootGameObjects()) foreach(var other in root.GetComponentsInChildren<Camera>(true))
                if(other!=cam && other.enabled && other.gameObject.activeInHierarchy)
                {Debug.LogWarning("TRAINEX visibility build: additional active camera; train geometry retained.");return;}
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var cavity=UniqueAt(cab.sourceModelRoot,Cavity.path);var shell=UniqueAt(cab.sourceModelRoot,Shell.path);
            if(!source || !cavity || !cavity.sharedMesh || !shell || !shell.sharedMesh)
            {Debug.LogWarning("TRAINEX visibility build: calibrated cabin hierarchy not found; geometry retained.");return;}
            var imported=source.GetComponentsInChildren<MeshFilter>(true);float sign=cavity.sharedMesh.bounds.center.x>0?-1f:1f;
            var scale=cavity.transform.lossyScale;
            if(Mathf.Abs(Mathf.Abs(scale.x)-1f)>.002f || Mathf.Abs(Mathf.Abs(scale.y)-1f)>.002f || Mathf.Abs(Mathf.Abs(scale.z)-1f)>.002f ||
                !MatchGeometry(cavity,Cavity,cavity.transform,sign,imported,source.transform,false) ||
                !MatchGeometry(shell,Shell,cavity.transform,sign,imported,source.transform,false) || !OpaqueShell(shell.GetComponent<MeshRenderer>()) ||
                !InGrid(Mirror(cavity.transform.InverseTransformPoint(cam.transform.position),sign),File.ReadAllBytes(GridPath)))
            {Debug.LogWarning("TRAINEX visibility build: live shell, transform, opacity or camera differs from audited geometry; train geometry retained.");return;}
            // Only the archived runtime hash authorizes permanent removal.
            // A newer runtime may still use per-camera visibility proofs checked live.
            bool canStrip=FileMatches("Assets/TRAINEX/Scene/Cabin/Runtime/TrainexCabinRuntime.cs","7b98e5d64ad50bcd2c562e33d0aee6ee8b79728ea66de7b216ff433338e48617",true);
            var proofRenderers=new List<MeshRenderer>();var proofMin=new List<Vector3>();var proofMax=new List<Vector3>();
            var refs=SceneReferences(scene);var buttons=cab.sourceModelRoot.GetComponentsInChildren<TrainexClickableControl>(true);
            var remove=new List<KeyValuePair<MeshFilter,Proof>>();var shadowOnly=new List<MeshRenderer>();int skipped=0;
            foreach(var p in Candidates)
            {
                var f=UniqueAt(cab.sourceModelRoot,p.path);var r=f?f.GetComponent<MeshRenderer>():null;
                if(!r || !MatchGeometry(f,p,cavity.transform,sign,imported,source.transform,true) || Protected(f,cab,refs,buttons)) {skipped++;continue;}
                if(p.exterior)
                {
                    proofRenderers.Add(r);proofMin.Add(p.proofMin);proofMax.Add(p.proofMax);
                }
                if(!canStrip)continue;
                // Keep larger exterior shadow casters: a mesh invisible through
                // windows may still cast a visible shadow. Small hidden decals
                // and below-floor fasteners are excluded from the render data.
                if(p.exterior && !p.path.StartsWith("DEC_",StringComparison.Ordinal) && r.enabled && r.gameObject.activeInHierarchy && r.shadowCastingMode!=ShadowCastingMode.Off)
                {shadowOnly.Add(r);continue;}
                remove.Add(new KeyValuePair<MeshFilter,Proof>(f,p));
            }
            if(!canStrip && proofRenderers.Count>0)
            {
                var budget=cab.GetComponent<TrainexCabinVisibilityBudget>();
                if(!budget)budget=cab.gameObject.AddComponent<TrainexCabinVisibilityBudget>();
                budget.proofShell=shell.GetComponent<MeshRenderer>();budget.proofCavity=cavity.transform;
                budget.proofSign=sign;budget.proofShellMatrix=cavity.transform.worldToLocalMatrix*shell.transform.localToWorldMatrix;
                budget.proofExterior=proofRenderers.ToArray();budget.proofMin=proofMin.ToArray();budget.proofMax=proofMax.ToArray();
                Debug.Log($"TRAINEX runtime proof: {proofRenderers.Count} exterior candidates; permanent removal disabled for changed runtime.");
            }
            int external=0,internalParts=0;long vertices=0,triangles=0;
            foreach(var item in remove)
            {
                var f=item.Key;var r=f.GetComponent<MeshRenderer>();var p=item.Value;
                // Detach mesh and materials, not just disable rendering. Unity
                // can omit unreferenced asset data from the player build.
                r.enabled=false;r.sharedMaterials=Array.Empty<Material>();f.sharedMesh=null;
                if(p.exterior)external++;else internalParts++;vertices+=p.vertices;triangles+=p.indices/3;
            }
            foreach(var r in shadowOnly)r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            Debug.Log($"TRAINEX WebGL train optimization: detached {external} exterior + {internalParts} internal meshes ({vertices:N0} vertices, {triangles:N0} triangles); {shadowOnly.Count} important shadow casters retained as shadows-only; {skipped} unverified/referenced candidates retained. Cab shell, windows, doors, camera grid and controls unchanged.");
        }
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(report==null || report.summary.platform!=BuildTarget.WebGL || scene.path!=ScenePath || !scene.IsValid())return;
            TrainexCabinRuntime cab=null;
            foreach(var go in scene.GetRootGameObjects()) {cab=go.GetComponentInChildren<TrainexCabinRuntime>(true);if(cab)break;}
            if(!cab || !cab.sourceModelRoot || !cab.driverCamera)return;
            // A validation or importer failure must not stop an otherwise valid build.
            // All planned exclusions are validated before any mesh is detached.
            try {StripCabin(scene,cab);} catch(Exception e) {Debug.LogWarning("TRAINEX visibility optimization stopped: "+e.Message);}
            try {OptimizeFoliage(scene,cab);} catch(Exception e) { Debug.LogWarning("TRAINEX foliage optimization stopped: "+e.Message); }
            if(global::TrainexSceneInstaller.IsMobileWebBuild) {
                try { OptimizeMobileTrees(scene); }
                catch(Exception e) { Debug.LogWarning("TRAINEX mobile tree LOD optimization stopped: "+e.Message); }
            }
        }
        static float BoxDistanceSquared(Bounds a,Bounds b)
        {
            var d=Vector3.Max(Vector3.zero,Vector3.Max(a.min-b.max,b.min-a.max));return d.sqrMagnitude;
        }
        static float RouteDistanceSquared(Bounds tile,List<Bounds> route)
        {
            float best=float.PositiveInfinity;
            foreach(var segment in route) {best=Mathf.Min(best,BoxDistanceSquared(tile,segment));if(best==0f)break;}
            return best;
        }
        static void OptimizeFoliage(Scene scene,TrainexCabinRuntime cab)
        {
            Transform railroad=null;
            foreach(var t in cab.sourceModelRoot.GetComponentsInChildren<Transform>(true))if(t.name=="Elevated_Railroad"){railroad=t;break;}
            var asset=Resources.Load<TextAsset>("TrainexTrack1Route");
            if(!railroad || !asset)return;
            Route route;
            try {route=JsonUtility.FromJson<Route>(asset.text);} catch {return;}
            if(route==null || route.points==null || route.points.Length<4)return;
            var segments=new List<Bounds>();Vector3 previous=railroad.TransformPoint(route.points[0]);
            if(!Finite(previous))return;
            for(int i=1;i<route.points.Length;i++)
            {
                var next=railroad.TransformPoint(route.points[i]);if(!Finite(next))return;
                var b=new Bounds(previous,Vector3.zero);b.Encapsulate(next);b.Expand(60f);segments.Add(b);previous=next;
            }
            // Include the authored camera and a 30 m clearance on each side of
            // every route segment (car length, chord, camera motion and offset).
            var home=new Bounds(cab.driverCamera.transform.position,Vector3.one*60f);segments.Add(home);
            // Runtime route wraps; protect the closing segment too.
            var closure=new Bounds(previous,Vector3.zero);closure.Encapsulate(railroad.TransformPoint(route.points[0]));closure.Expand(60f);segments.Add(closure);
            try { OptimizeGroundAndRocks(scene,segments); } catch(Exception e) { Debug.LogWarning("TRAINEX ground/rock budget skipped: "+e.Message); }
            int[] bands=new int[3];long original=0,reduced=0;
            var used=new HashSet<MeshFilter>();
            foreach(var go in scene.GetRootGameObjects()) foreach(var root in go.GetComponentsInChildren<Transform>(true))
            {
                if(root.name!="TRAINEX_Landscape3D" || !root.gameObject.activeInHierarchy)continue;
                foreach(var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!used.Add(mf) || !mf.name.StartsWith("Grove_",StringComparison.Ordinal) || !mf.name.EndsWith("_Leaves",StringComparison.Ordinal))continue;
                    var renderer=mf.GetComponent<MeshRenderer>();var mesh=mf.sharedMesh;
                    if(!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy || !mesh || mf.GetComponent<Collider>() || renderer.sharedMaterials.Length!=1 || renderer.shadowCastingMode!=ShadowCastingMode.Off)continue;
                    string path=AssetDatabase.GetAssetPath(mesh);
                    if(!path.StartsWith("Assets/TRAINEX/Landscape3D/Grove_",StringComparison.Ordinal))continue;
                    float d2=RouteDistanceSquared(renderer.bounds,segments);
                    bool mobile=global::TrainexSceneInstaller.IsMobileWebBuild;
                    int band=mobile?(d2>=200f*200f?2:d2>=70f*70f?1:0):(d2>=350f*350f?2:d2>=200f*200f?1:d2>=120f*120f?0:-1);
                    if(band<0)continue;
                    int stride=mobile?(band==2?64:band==1?20:3):(band==2?40:band==1?14:4);
                    var lod=ThinQuads(mesh,stride,mobile?(band==2?2.1f:band==1?1.65f:1.15f):(band==2?2.1f:band==1?1.7f:1.25f));
                    if(!lod)continue;
                    original+=(long)mesh.GetIndexCount(0)/3;reduced+=(long)lod.GetIndexCount(0)/3;
                    mf.sharedMesh=lod;bands[band]++;
                }
            }
            Debug.Log($"TRAINEX WebGL distant foliage: {bands[0]} mid, {bands[1]} far, {bands[2]} very far tiles; {original:N0} -> {reduced:N0} triangles. Near-capable tiles, bark, tracks and textures unchanged.");
        }

        // TRAINEX_ULTRA_DISTANCE_V1. Only the temporary WebGL build scene is edited.
        // Ground is a validated regular grid. Every tile keeps its full perimeter:
        // adjacent near/far tiles share the same indices, with no T-junctions.
        static void OptimizeGroundAndRocks(Scene scene,List<Bounds> route)
        {
            var refs=SceneReferences(scene);
            long before=0,after=0;int ground=0,rocks=0,trees=0;
            var seen=new HashSet<MeshFilter>();
            foreach(var go in scene.GetRootGameObjects()) foreach(var land in go.GetComponentsInChildren<Transform>(true))
            {
                if(land.name!="TRAINEX_Landscape3D" || !land.gameObject.activeInHierarchy)continue;
                foreach(var f in land.GetComponentsInChildren<MeshFilter>(false))
                {
                    if(!seen.Add(f))continue;
                    var r=f.GetComponent<MeshRenderer>();var m=f.sharedMesh;
                    if(!r || !r.enabled || !m || !m.isReadable || m.subMeshCount!=1 ||
                       r.sharedMaterials.Length!=1 || m.GetTopology(0)!=MeshTopology.Triangles ||
                       f.GetComponent<Collider>() || refs.Contains(f) || refs.Contains(r) || refs.Contains(m))continue;
                    var path=AssetDatabase.GetAssetPath(m);
                    Mesh simplified=null;
                    bool terrain=f.transform.parent==land && f.name=="Terrain" &&
                        (path=="Assets/TRAINEX/Landscape3D/Terrain.asset" ||
                         (path.StartsWith("Assets/TRAINEX/Environment/Ground/Generated/",StringComparison.Ordinal) &&
                          path.EndsWith("/TerrainRelief.asset",StringComparison.Ordinal)));
                    bool rock=f.name.StartsWith("RockTile_",StringComparison.Ordinal) &&
                        f.transform.parent && f.transform.parent.name=="TRAINEX_Modular_RocksV12" &&
                        path.StartsWith("Assets/TRAINEX/Environment/Trees/GeneratedV12Rocks/",StringComparison.Ordinal);
                    float distance=Mathf.Sqrt(RouteDistanceSquared(r.bounds,route));
                    if(terrain) simplified=CoarseGround(f,route);
                    else if(rock && (global::TrainexSceneInstaller.IsMobileWebBuild || distance>=120f))
                        simplified=ClusterRock(f,global::TrainexSceneInstaller.IsMobileWebBuild?(distance>=200f?1.0f:distance>=70f?.48f:.20f):(distance>=350f?.8f:distance>=200f?.38f:.18f));
                    if(!simplified)continue;
                    before+=(long)m.GetIndexCount(0)/3;after+=(long)simplified.GetIndexCount(0)/3;
                    f.sharedMesh=simplified;
                    if(terrain)ground++;
                    else {rocks++;if(global::TrainexSceneInstaller.IsMobileWebBuild || distance>=200f)r.shadowCastingMode=ShadowCastingMode.Off;}
                }
                // The existing authored tree LODs already keep detailed near trees.
                // For distant silhouettes, turn off shadows and let Unity cull
                // only below a tiny screen fraction. No extra mesh copies.
                foreach(var lod in land.GetComponentsInChildren<LODGroup>(false))
                {
                    var t=lod.transform;
                    if(!t.parent || t.parent.name!="TRAINEX_Modular_DistantSilhouettesV6" ||
                       !t.name.StartsWith("TXSilhouette_",StringComparison.Ordinal))continue;
                    var levels=lod.GetLODs();if(levels.Length!=1)continue;
                    foreach(var renderer in levels[0].renderers)if(renderer)renderer.shadowCastingMode=ShadowCastingMode.Off;
                    levels[0].screenRelativeTransitionHeight=global::TrainexSceneInstaller.IsMobileWebBuild?.012f:.004f;
                    lod.SetLODs(levels);trees++;
                }
            }
            Debug.Log($"TRAINEX Ultra terrain/rock: {ground} ground meshes, {rocks} rock tiles, {trees} far tree LODs; {before:N0} -> {after:N0} triangles. Source geometry retained.");
        }
        // TRAINEX_MOBILE_WEB_BUILD_R1: use the existing authored low-detail trees.
        // Only generated V6 tree mesh renderers are considered. Preserve every
        // object/transform and skip externally referenced or ambiguous meshes.
        static void OptimizeMobileTrees(Scene scene)
        {
            var refs=SceneReferences(scene,true);
            var groups=new List<LODGroup>();
            var lodUses=new Dictionary<Renderer,int>();
            foreach(var go in scene.GetRootGameObjects())foreach(var lod in go.GetComponentsInChildren<LODGroup>(true))
            {
                groups.Add(lod);
                foreach(var level in lod.GetLODs())foreach(var r in level.renderers)
                    if(r){lodUses.TryGetValue(r,out int count);lodUses[r]=count+1;}
            }
            int reduced=0, skipped=0;long detachedIndices=0;
            foreach(var lod in groups)
            {
                var t=lod.transform;
                if(!t.parent || t.parent.name!="TRAINEX_Modular_TreesV5" ||
                   !t.parent.parent || t.parent.parent.name!="TRAINEX_Landscape3D" ||
                   !t.name.StartsWith("TXTree_",StringComparison.Ordinal) || !t.gameObject.activeInHierarchy)continue;
                var levels=lod.GetLODs();
                if(levels.Length!=2 || levels[0].renderers.Length!=2 || levels[1].renderers.Length!=2){skipped++;continue;}
                bool safe=true;
                var highs=new List<MeshFilter>();
                foreach(var r in levels[0].renderers)
                {
                    var f=r?r.GetComponent<MeshFilter>():null;
                    if(!f || !(r is MeshRenderer) || !f.sharedMesh || refs.Contains(f) || refs.Contains(r) ||
                       refs.Contains(f.sharedMesh) || !lodUses.TryGetValue(r,out int uses) || uses!=1 ||
                       (r.name!="DetailedBranches" && r.name!="LeafSprays") ||
                       !r.transform.IsChildOf(t) ||
                       !AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith("Assets/TRAINEX/Environment/Trees/GeneratedV6/",StringComparison.Ordinal))
                    {safe=false;break;}
                    foreach(var c in r.GetComponents<Component>())
                        if(!c || (!(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer)))safe=false;
                    highs.Add(f);
                }
                foreach(var r in levels[1].renderers)
                {
                    var f=r?r.GetComponent<MeshFilter>():null;
                    if(!f || !(r is MeshRenderer) || !f.sharedMesh || !r.enabled ||
                       (r.name!="DistantTrunk" && r.name!="DistantCrown") ||
                       !r.transform.IsChildOf(t) ||
                       !AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith("Assets/TRAINEX/Environment/Trees/GeneratedV6/",StringComparison.Ordinal))
                        safe=false;
                }
                if(!safe){skipped++;continue;}
                lod.SetLODs(new[]{new LOD(.012f,levels[1].renderers)});
                foreach(var f in highs)
                {
                    for(int i=0;i<f.sharedMesh.subMeshCount;i++)detachedIndices+=f.sharedMesh.GetIndexCount(i);
                    var r=f.GetComponent<MeshRenderer>();
                    r.enabled=false;r.sharedMaterials=Array.Empty<Material>();f.sharedMesh=null;
                }
                foreach(var r in levels[1].renderers)r.shadowCastingMode=ShadowCastingMode.Off;
                lod.RecalculateBounds();reduced++;
            }
            Debug.Log($"TRAINEX mobile authored tree LODs: {reduced} trees reduced, {skipped} retained; {detachedIndices/3:N0} high-detail triangle references detached. Actual asset savings depend on shared references.");
        }
        static Mesh CompactMesh(Mesh src,Vector3[] positions,Vector2[] uv,List<int> triangles,string suffix)
        {
            if(triangles.Count==0 || triangles.Count>=src.GetIndexCount(0))return null;
            var map=new Dictionary<int,int>();var v=new List<Vector3>();var u=new List<Vector2>();var t=new List<int>();
            var normals=src.normals;var tangents=src.tangents;var n=new List<Vector3>();var tan=new List<Vector4>();
            bool keepNormals=positions.Length==src.vertexCount && normals.Length==positions.Length && suffix=="Ground";
            bool keepTangents=keepNormals && tangents.Length==positions.Length;
            foreach(int i in triangles)
            {
                if(!map.TryGetValue(i,out int j))
                {
                    j=v.Count;map.Add(i,j);v.Add(positions[i]);u.Add(uv[i]);
                    if(keepNormals)n.Add(normals[i]);if(keepTangents)tan.Add(tangents[i]);
                }
                t.Add(j);
            }
            var m=new Mesh{name=src.name+"_TRAINEX_"+suffix,indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(v);m.SetUVs(0,u);m.SetTriangles(t,0);
            if(keepNormals)m.SetNormals(n);else m.RecalculateNormals();
            if(keepTangents)m.SetTangents(tan);else m.RecalculateTangents();
            m.RecalculateBounds();m.bounds=src.bounds;return m;
        }
        static Mesh CoarseGround(MeshFilter f,List<Bounds> route)
        {
            var src=f.sharedMesh;var v=src.vertices;var uv=src.uv;var ix=src.GetIndices(0);
            if(v.Length<100 || uv.Length!=v.Length || ix.Length<6)return null;
            // Generator emits row-major vertices with the exact two triangles per cell.
            int row=ix[1];if(row<2 || v.Length%row!=0)return null;
            int nx=row-1,nz=v.Length/row-1;if(nz<1 || ix.Length!=nx*nz*6)return null;
            for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
            {
                int i=z*row+x,j=(z*nx+x)*6;
                if(ix[j]!=i||ix[j+1]!=i+row||ix[j+2]!=i+1||ix[j+3]!=i+1||ix[j+4]!=i+row||ix[j+5]!=i+row+1)return null;
            }
            var t=new List<int>(ix.Length);const int tile=16;
            for(int z=0;z<nz;z+=tile)for(int x=0;x<nx;x+=tile)
            {
                int x1=Math.Min(x+tile,nx),z1=Math.Min(z+tile,nz);
                var bounds=new Bounds(f.transform.TransformPoint(v[z*row+x]),Vector3.zero);
                for(int j=z;j<=z1;j++)for(int i=x;i<=x1;i++)bounds.Encapsulate(f.transform.TransformPoint(v[j*row+i]));
                // Near ground and all station vicinity stay full geometry.
                // Only flatten the interiors of far grid tiles; keep skyline/edges.
                float d=Mathf.Sqrt(RouteDistanceSquared(bounds,route));
                int step=global::TrainexSceneInstaller.IsMobileWebBuild?(d>=100f?16:d>=35f?8:d>0.01f?4:1):(d>=350f?16:d>=200f?8:d>=120f?4:1);
                for(int j=z;j<z1;j+=step)for(int i=x;i<x1;i+=step)
                {
                    int a=Math.Min(i+step,x1),b=Math.Min(j+step,z1);
                    if(a-i<2 || b-j<2 || step==1)
                    {
                        for(int zz=j;zz<b;zz++)for(int xx=i;xx<a;xx++)
                        {int k=zz*row+xx;t.Add(k);t.Add(k+row);t.Add(k+1);t.Add(k+1);t.Add(k+row);t.Add(k+row+1);}
                        continue;
                    }
                    // Keep all cell perimeter samples even when neighbor uses another LOD.
                    int center=((j+b)/2)*row+(i+a)/2;
                    var edge=new List<int>();
                    for(int zz=j;zz<b;zz++)edge.Add(zz*row+i);
                    for(int xx=i;xx<a;xx++)edge.Add(b*row+xx);
                    for(int zz=b;zz>j;zz--)edge.Add(zz*row+a);
                    for(int xx=a;xx>i;xx--)edge.Add(j*row+xx);
                    for(int k=0;k<edge.Count;k++){t.Add(center);t.Add(edge[k]);t.Add(edge[(k+1)%edge.Count]);}
                }
            }
            return CompactMesh(src,v,uv,t,"Ground");
        }
        static Mesh ClusterRock(MeshFilter f,float cell)
        {
            var src=f.sharedMesh;var v=src.vertices;var uv=src.uv;
            if(v.Length<64 || uv.Length!=v.Length)return null;
            // Rock tiles contain many small boulders. Quantize in world units,
            // but do not merge across major normal changes or texture seams.
            var normals=src.normals;if(normals.Length!=v.Length)return null;
            var buckets=new Dictionary<string,int>();
            var positions=new List<Vector3>();var uvs=new List<Vector2>();
            var counts=new List<int>();var remap=new int[v.Length];
            for(int i=0;i<v.Length;i++)
            {
                var w=f.transform.TransformPoint(v[i]);var n=normals[i];
                string k=$"{Mathf.FloorToInt(w.x/cell)},{Mathf.FloorToInt(w.y/cell)},{Mathf.FloorToInt(w.z/cell)}:"+
                    $"{Mathf.RoundToInt(n.x*1.5f)},{Mathf.RoundToInt(n.y*1.5f)},{Mathf.RoundToInt(n.z*1.5f)}:"+
                    $"{Mathf.FloorToInt(uv[i].x*2)},{Mathf.FloorToInt(uv[i].y*2)}";
                if(!buckets.TryGetValue(k,out int j)){j=positions.Count;buckets.Add(k,j);positions.Add(Vector3.zero);uvs.Add(Vector2.zero);counts.Add(0);}
                positions[j]+=v[i];uvs[j]+=uv[i];counts[j]++;remap[i]=j;
            }
            for(int i=0;i<positions.Count;i++){positions[i]/=counts[i];uvs[i]/=counts[i];}
            var idx=src.GetIndices(0);var tri=new List<int>();var unique=new HashSet<(int,int,int)>();
            for(int i=0;i<idx.Length;i+=3)
            {
                int a=remap[idx[i]],b=remap[idx[i+1]],c=remap[idx[i+2]];
                if(a==b||a==c||b==c||Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]).sqrMagnitude<1e-12f)continue;
                // Deduplicate rotations only, preserving winding.
                var key=a<b&&a<c?(a,b,c):b<c?(b,c,a):(c,a,b);
                if(unique.Add(key)){tri.Add(a);tri.Add(b);tri.Add(c);}
            }
            // Reject over-aggressive collapse of an entire tile.
            if(tri.Count<idx.Length*.015f)return null;
            return CompactMesh(src,positions.ToArray(),uvs.ToArray(),tri,"Rocks");
        }

        static Mesh ThinQuads(Mesh src,int stride,float width)
        {
            if(!src.isReadable || src.subMeshCount!=1 || src.vertexCount<16 || src.vertexCount%4!=0 || src.GetTopology(0)!=MeshTopology.Triangles)return null;
            var v=src.vertices;var uv=src.uv;var idx=src.GetIndices(0);int quads=v.Length/4;
            if(uv.Length!=v.Length || idx.Length!=quads*6)return null;
            // Exact topology check of TrainexLandscape.PlantMesh.Quad.
            for(int q=0;q<quads;q++) {int k=q*4,j=q*6;if(idx[j]!=k||idx[j+1]!=k+2||idx[j+2]!=k+1||idx[j+3]!=k+1||idx[j+4]!=k+2||idx[j+5]!=k+3)return null;}
            var vs=new List<Vector3>();var uvs=new List<Vector2>();var ts=new List<int>();
            for(int q=0;q<quads;q+=stride)
            {
                int take=q+(q/stride)%Math.Min(stride,quads-q),k=take*4,o=vs.Count;
                var a=(v[k]+v[k+1])*.5f;var b=(v[k+2]+v[k+3])*.5f;
                vs.Add(a+(v[k]-a)*width);vs.Add(a+(v[k+1]-a)*width);vs.Add(b+(v[k+2]-b)*width);vs.Add(b+(v[k+3]-b)*width);
                for(int j=0;j<4;j++)uvs.Add(uv[k+j]);ts.Add(o);ts.Add(o+2);ts.Add(o+1);ts.Add(o+1);ts.Add(o+2);ts.Add(o+3);
            }
            var m=new Mesh{name=src.name+"_TRAINEX_Far_"+stride,indexFormat=vs.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(vs);m.SetUVs(0,uvs);m.SetTriangles(ts,0);m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
            var bounds=src.bounds;bounds.Encapsulate(m.bounds);m.bounds=bounds;return m;
        }
    }
}

