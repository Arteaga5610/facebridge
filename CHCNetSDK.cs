using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace FaceBridge
{
    public static partial class CHCNetSDK
    {

        #region HCNetSDK.dll macro definition

        public const int SERIALNO_LEN = 48; //serial number length
        public const int NET_DVR_DEV_ADDRESS_MAX_LEN = 129; //device address max length
        public const int NET_DVR_LOGIN_USERNAME_MAX_LEN = 64;   //login username max length
        public const int NET_DVR_LOGIN_PASSWD_MAX_LEN = 64;     //login password max length

        public const int NET_DVR_PASSWORD_ERROR = 1;  // Username or Password error
        public const int NET_DVR_USER_LOCKED = 153;

        public const int ACS_CARD_NO_LEN = 32;
        public const int MAX_CARD_READER_NUM_512 = 512;

        public const int NET_DVR_GET_FACE = 2566;     // 获取人脸
        public const int NET_DVR_SET_FACE = 2567;
        public const int ERROR_MSG_LEN = 32;
        public const int NET_DVR_DEL_FACE_PARAM_CFG = 2509;
        public const int NET_DVR_CAPTURE_FACE_INFO = 2510; // 采集人脸

        // =======================
        // 🔹 NUEVAS CONSTANTES PARA HUELLA
        // =======================
        public const int MAX_FINGER_PRINT_LEN = 768;    // tamaño máximo de plantilla
        public const int MAX_FINGER_PRINT_NUM = 10;     // número máx. de dedos
        public const int NET_SDK_EMPLOYEE_NO_LEN = 32;  // longitud de código empleado

        // 🔹 COMANDOS REMOTOS (para huella)
        public const int NET_DVR_SET_FINGERPRINT = 2564;           // 下发指纹 (subir huella)
        public const int NET_DVR_CAPTURE_FINGERPRINT_INFO = 2504;  // 采集指纹 (capturar huella)

        public const int NET_SDK_GET_NEXT_STATUS_SUCCESS = 1000;
        public const int NET_SDK_GET_NEXT_STATUS_NEED_WAIT = 1001;
        public const int NET_SDK_GET_NEXT_STATUS_FINISH = 1002;
        public const int NET_SDK_GET_NEXT_STATUS_FAILED = 1003;

        public const int MAX_FACE_NUM = 2;
        public const string DLL_NAME = "HCNetSDK.dll";

        #endregion


        #region HCNetSDK.dll structure definition
        // =======================
        // ESTRUCTURAS EXISTENTES (CARD/FACE) — SIN CAMBIOS
        // =======================

        [StructLayoutAttribute(LayoutKind.Sequential)]
        public struct NET_DVR_DEVICEINFO_V30
        {
            [MarshalAsAttribute(UnmanagedType.ByValArray, SizeConst = SERIALNO_LEN, ArraySubType = UnmanagedType.I1)]
            public byte[] sSerialNumber;    //serial number
            public byte byAlarmInPortNum;   //Number of Alarm input
            public byte byAlarmOutPortNum;  //Number of Alarm Output
            public byte byDiskNum;          //Number of Hard Disk
            public byte byDVRType;          //DVR Type
            public byte byChanNum;          //Number of Analog Channel
            public byte byStartChan;        //First Channel No.
            public byte byAudioChanNum;     //Number of Audio Channel
            public byte byIPChanNum;        //Maximum number of IP Channel low
            public byte byZeroChanNum;      //Zero channel encoding number
            public byte byMainProto;        //Main stream protocol
            public byte bySubProto;         //Sub stream protocol
            public byte bySupport;          //Ability bitset
            public byte bySupport1;
            public byte bySupport2;
            public ushort wDevType;         //device type
            public byte bySupport3;
            public byte byMultiStreamProto;
            public byte byStartDChan;
            public byte byStartDTalkChan;
            public byte byHighDChanNum;
            public byte bySupport4;
            public byte byLanguageType;
            public byte byVoiceInChanNum;
            public byte byStartVoiceInChanNo;
            public byte bySupport5;
            public byte bySupport6;
            public byte byMirrorChanNum;
            public ushort wStartMirrorChanNo;
            public byte bySupport7;
            public byte byRes2;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct NET_DVR_FACE_COND
        {
            public int dwSize;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = ACS_CARD_NO_LEN)]
            public byte[] byCardNo;   // 人脸关联的卡号
            public int dwFaceNum;     // 数量 (获取时 0xffffffff 全部)
            public int dwEnableReaderNo; // 人脸读卡器编号
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 124)]
            public byte[] byRes;
            public void init()
            {
                byCardNo = new byte[ACS_CARD_NO_LEN];
                byRes = new byte[124];
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct NET_DVR_FACE_RECORD
        {
            public int dwSize;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = ACS_CARD_NO_LEN)]
            public byte[] byCardNo;
            public int dwFaceLen;
            public IntPtr pFaceBuffer;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 128)]
            public byte[] byRes;
            public void init()
            {
                byCardNo = new byte[ACS_CARD_NO_LEN];
                byRes = new byte[128];
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct NET_DVR_DEVICEINFO_V40
        {
            public NET_DVR_DEVICEINFO_V30 struDeviceV30;
            public byte bySupportLock;
            public byte byRetryLoginTime;
            public byte byPasswordLevel;
            public byte byProxyType;
            public uint dwSurplusLockTime;
            public byte byCharEncodeType;
            public byte bySupportDev5;
            public byte bySupport;
            public byte byLoginMode;
            public uint dwOEMCode;
            public int iResidualValidity;
            public byte byResidualValidity;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 243)]
            public byte[] byRes2;
        }

        public delegate void LoginResultCallBack(int lUserID, uint dwResult, ref NET_DVR_DEVICEINFO_V30 lpDeviceInfo, IntPtr pUser);

        [StructLayoutAttribute(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public struct NET_DVR_USER_LOGIN_INFO
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = NET_DVR_DEV_ADDRESS_MAX_LEN)]
            public string sDeviceAddress;
            public byte byUseTransport;
            public ushort wPort;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = NET_DVR_LOGIN_USERNAME_MAX_LEN)]
            public string sUserName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = NET_DVR_LOGIN_PASSWD_MAX_LEN)]
            public string sPassword;
            public LoginResultCallBack cbLoginResult;
            public IntPtr pUser;
            public bool bUseAsynLogin;
            public byte byProxyType;
            public byte byUseUTCTime;
            public byte byLoginMode;
            public byte byHttps;
            public int iProxyID;
            public byte byVerifyMode;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 119, ArraySubType = UnmanagedType.I1)]
            public byte[] byRes3;
        }

        [StructLayoutAttribute(LayoutKind.Sequential)]
        public struct NET_DVR_FACE_STATUS
        {
            public int dwSize;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = ACS_CARD_NO_LEN, ArraySubType = UnmanagedType.I1)]
            public byte[] byCardNo;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = ERROR_MSG_LEN, ArraySubType = UnmanagedType.I1)]
            public byte[] byErrorMsg; // 当 byCardReaderRecvStatus 为4 时，表示已存在该人脸的卡号
            public int dwReaderNo;
            public byte byRecvStatus; // 0-fail,1-ok,2-retry/quality,3-full,4-exist,5-illegal id
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 131, ArraySubType = UnmanagedType.I1)]
            public byte[] byRes;
            public void init()
            {
                byCardNo = new byte[ACS_CARD_NO_LEN];
                byErrorMsg = new byte[ERROR_MSG_LEN];
                byRes = new byte[131];
            }
        }

        [StructLayoutAttribute(LayoutKind.Sequential)]
        public struct NET_DVR_CAPTURE_FACE_COND
        {
            public int dwSize;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 128, ArraySubType = UnmanagedType.I1)]
            public byte[] byRes;
            public void init()
            {
                byRes = new byte[128];
            }
        }

        [StructLayoutAttribute(LayoutKind.Sequential)]
        public struct NET_DVR_CAPTURE_FACE_CFG
        {
            public int dwSize;
            public int dwFaceTemplate1Size;
            public IntPtr pFaceTemplate1Buffer;
            public int dwFaceTemplate2Size;
            public IntPtr pFaceTemplate2Buffer;
            public int dwFacePicSize;
            public IntPtr pFacePicBuffer;
            public byte byFaceQuality1;
            public byte byFaceQuality2;
            public byte byCaptureProgress;
            public byte byRes1;
            public int dwInfraredFacePicSize;
            public IntPtr pInfraredFacePicBuffer;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 116, ArraySubType = UnmanagedType.I1)]
            public byte[] byRes;
            public void init()
            {
                byRes = new byte[116];
            }
        }

        [StructLayoutAttribute(LayoutKind.Sequential)]
        public struct NET_DVR_FACE_PARAM_CTRL_CARDNO
        {
            public int dwSize;
            public byte byMode; // 0-按卡号方式删除，1-按读卡器删除
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3, ArraySubType = UnmanagedType.I1)]
            public byte[] byRes1;
            public NET_DVR_FACE_PARAM_BYCARD struByCard;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64, ArraySubType = UnmanagedType.I1)]
            public byte[] byRes;
            public void init()
            {
                byRes1 = new byte[3];
                byRes = new byte[64];
                struByCard.init();
            }
        }

        [StructLayoutAttribute(LayoutKind.Sequential)]
        public struct NET_DVR_FACE_PARAM_BYCARD
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = ACS_CARD_NO_LEN, ArraySubType = UnmanagedType.I1)]
            public byte[] byCardNo;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MAX_CARD_READER_NUM_512, ArraySubType = UnmanagedType.I1)]
            public byte[] byEnableCardReader;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MAX_FACE_NUM, ArraySubType = UnmanagedType.I1)]
            public byte[] byFaceID;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 42, ArraySubType = UnmanagedType.I1)]
            public byte[] byRes1;
            public void init()
            {
                byCardNo = new byte[ACS_CARD_NO_LEN];
                byEnableCardReader = new byte[MAX_CARD_READER_NUM_512];
                byFaceID = new byte[MAX_FACE_NUM];
                byRes1 = new byte[42];
            }
        }

        // =======================
        // 🔹 NUEVAS ESTRUCTURAS PARA HUELLA
        // =======================

        /// <summary>
        /// Condición para captura de huella
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct NET_DVR_CAPTURE_FINGERPRINT_COND
        {
            public int dwSize;
            public byte byFingerPrintPicType;   // 0=none/por defecto, 1=raw/depende de modelo
            public byte byFingerNo;             // 1..10
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 126)]
            public byte[] byRes;
            public void init()
            {
                byRes = new byte[126];
            }
        }

        /// <summary>
        /// Resultado/config de captura (plantilla y opcional imagen)
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct NET_DVR_CAPTURE_FINGERPRINT_CFG
        {
            public int dwSize;
            public int dwFingerPrintDataSize;   // tamaño real de plantilla
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = MAX_FINGER_PRINT_LEN)]
            public byte[] byFingerData;         // buffer de plantilla (máx 768)
            public int dwFingerPrintPicSize;    // tamaño de imagen (si el equipo la envía)
            public IntPtr pFingerPrintPicBuffer;
            public byte byFingerNo;             // 1..10
            public byte byFingerPrintQuality;   // 1..100
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 62)]
            public byte[] byRes;
            public void init()
            {
                byFingerData = new byte[MAX_FINGER_PRINT_LEN];
                byRes = new byte[62];
            }
        }
// ---------------------------------------------
// Condición para SET_FINGERPRINT (grabar huella)
// ---------------------------------------------
[StructLayout(LayoutKind.Sequential)]
public struct NET_DVR_FINGERPRINT_COND
{
    public int dwSize;
    public int dwFingerprintNum;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = CHCNetSDK.ACS_CARD_NO_LEN)]
    public byte[] byCardNo;
    public int dwEnableReaderNo;
    public byte byFingerPrintID;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 131)]
    public byte[] byRes;

    public void init()
    {
        byCardNo = new byte[CHCNetSDK.ACS_CARD_NO_LEN];
        byRes = new byte[131];
    }
}

        /// <summary>
        /// Registro para subir una huella al equipo
        /// </summary>
        
[StructLayout(LayoutKind.Sequential)]
public struct NET_DVR_FINGERPRINT_RECORD
{
    public int dwSize;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = CHCNetSDK.ACS_CARD_NO_LEN)]
    public byte[] byCardNo; //指纹关联的卡号
    public int dwFingerPrintLen; //指纹数据长度
    public int dwEnableReaderNo;//需要下发指纹的读卡器编号
    public byte byFingerPrintID;//手指编号，有效值范围为1-10
    public byte byFingerType;//指纹类型  0-普通指纹，1-胁迫指纹
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 30)]
    public byte[] byRes1;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = CHCNetSDK.MAX_FINGER_PRINT_LEN)]
    public byte[] byFingerData;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 96)]
    public byte[] byRes;

    public void init()
    {
        byCardNo = new byte[CHCNetSDK.ACS_CARD_NO_LEN];
        byRes1 = new byte[30];
        byFingerData = new byte[CHCNetSDK.MAX_FINGER_PRINT_LEN];
        byRes = new byte[96];
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct NET_DVR_FINGERPRINT_STATUS
{
    public int dwSize;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = CHCNetSDK.ACS_CARD_NO_LEN)]
    public byte[] byCardNo;
    public byte byCardReaderRecvStatus;//指纹读卡器状态
    public byte byFingerPrintID;//手指编号，有效值范围为1-10
    public byte byFingerType;//指纹类型  0-普通指纹，1-胁迫指纹
    public byte byRecvStatus;//主机错误状态：0-成功，...
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = CHCNetSDK.ERROR_MSG_LEN)]
    public byte[] byErrorMsg;
    public int dwCardReaderNo;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 20)]
    public byte[] byRes;

    public void init()
    {
        byCardNo = new byte[CHCNetSDK.ACS_CARD_NO_LEN];
        byErrorMsg = new byte[CHCNetSDK.ERROR_MSG_LEN];
        byRes = new byte[20];
    }
}


        #endregion


        #region  HCNetSDK.dll function definition
        // ======== EXISTENTES (FACE/CARD) ========

        [DllImport(DLL_NAME)]
        public static extern bool NET_DVR_Init();

        [DllImport(DLL_NAME)]
        public static extern int NET_DVR_Login_V40(ref NET_DVR_USER_LOGIN_INFO pLoginInfo, ref NET_DVR_DEVICEINFO_V40 lpDeviceInfo);

        [DllImport(DLL_NAME)]
        public static extern uint NET_DVR_GetLastError();

        [DllImport(DLL_NAME)]
        public static extern bool NET_DVR_SetLogToFile(int nLogLevel, string strLogDir, bool bAutoDel);

        public delegate void RemoteConfigCallback(uint dwType, IntPtr lpBuffer, uint dwBufLen, IntPtr pUserData);

        [DllImport(DLL_NAME)]
        public static extern int NET_DVR_StartRemoteConfig(int lUserID, int dwCommand, IntPtr lpInBuffer, int dwInBufferLen, RemoteConfigCallback cbStateCallback, IntPtr pUserData);

        [DllImport(DLL_NAME)]
        public static extern int NET_DVR_GetNextRemoteConfig(int lHandle, ref NET_DVR_FACE_RECORD lpOutBuff, int dwOutBuffSize);

        [DllImport(DLL_NAME)]
        public static extern int NET_DVR_StopRemoteConfig(int lHandle);

        // === Versión para ROSTROS (FACE) ===
        [DllImport(DLL_NAME)]
        public static extern int NET_DVR_SendWithRecvRemoteConfig(
            int lHandle,
            ref NET_DVR_FACE_RECORD lpInBuff,
            int dwInBuffSize,
            ref NET_DVR_FACE_STATUS lpOutBuff,
            int dwOutBuffSize,
            IntPtr dwOutDataLen);

        // === Versión para HUELLA (FINGERPRINT) ===
          [DllImport(DLL_NAME)]
          public static extern int NET_DVR_SendWithRecvRemoteConfig(
            int lHandle,
            ref NET_DVR_FINGERPRINT_RECORD lpInBuff,
            int dwInBuffSize,
            ref NET_DVR_FINGERPRINT_STATUS lpOutBuff,
            int dwOutBuffSize,
            IntPtr dwOutDataLen);
                [DllImport(DLL_NAME)]
        public static extern bool NET_DVR_RemoteControl(int lUserID, int dwCommand, ref NET_DVR_FACE_PARAM_CTRL_CARDNO lpInBuffer, int dwInBufferSize);

        [DllImport(DLL_NAME)]
        public static extern int NET_DVR_GetNextRemoteConfig(int lHandle, ref NET_DVR_CAPTURE_FACE_CFG lpOutBuff, int dwOutBuffSize);

        // ======== NUEVOS OVERLOADS (FINGERPRINT) ========

        /// <summary>
        /// Captura de huella: obtener siguiente bloque con plantilla/imágen
        /// </summary>
        [DllImport(DLL_NAME)]
        public static extern int NET_DVR_GetNextRemoteConfig(
            int lHandle,
            ref NET_DVR_CAPTURE_FINGERPRINT_CFG lpOutBuff,
            int dwOutBuffSize
        );

        /// <summary>
        /// Enviar plantilla de huella y recibir estado (subida de huella)
        /// </summary>

        #endregion
    }
}
