using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace FaceBridge
{
    public class HikClient
    {
        private readonly string _ip;
        private readonly ushort _port;
        private readonly string _user;
        private readonly string _pass;

        public int UserId { get; private set; } = -1;

        public HikClient()
        {
            // Ajusta a tu dispositivo
            _ip = "192.168.22.21";
            _port = 8000;
            _user = "admin";
            _pass = "Eureca2025";
        }

        // Inicializar SDK y loguear
        public void InitAndLogin()
        {
            if (!CHCNetSDK.NET_DVR_Init())
                throw new Exception("NET_DVR_Init failed: " + CHCNetSDK.NET_DVR_GetLastError());

            var login = new CHCNetSDK.NET_DVR_USER_LOGIN_INFO
            {
                sDeviceAddress = _ip,
                wPort = _port,
                sUserName = _user,
                sPassword = _pass,
                bUseAsynLogin = false
            };

            var info = new CHCNetSDK.NET_DVR_DEVICEINFO_V40();
            UserId = CHCNetSDK.NET_DVR_Login_V40(ref login, ref info);
            if (UserId < 0)
                throw new Exception("Login failed: " + CHCNetSDK.NET_DVR_GetLastError());
        }

        /// <summary>
        /// Sube la foto JPG y la asocia a una tarjeta en un lector.
        /// </summary>
        public bool SetFace(string cardNo, int readerNo, byte[] jpg)
        {
            if (UserId < 0) return false;
            if (jpg == null || jpg.Length == 0) return false;

            // -------- 1) FACE_COND --------
            var cond = new CHCNetSDK.NET_DVR_FACE_COND();
            cond.init();
            cond.dwSize = Marshal.SizeOf(cond);
            cond.dwFaceNum = 1;
            cond.dwEnableReaderNo = readerNo;

            byte[] cardBytes = Encoding.ASCII.GetBytes(cardNo ?? "");
            Array.Copy(cardBytes, cond.byCardNo, Math.Min(cardBytes.Length, cond.byCardNo.Length));

            int condSize = Marshal.SizeOf(cond);
            IntPtr ptrCond = Marshal.AllocHGlobal(condSize);
            Marshal.StructureToPtr(cond, ptrCond, false);

            int handle = CHCNetSDK.NET_DVR_StartRemoteConfig(
                UserId,
                CHCNetSDK.NET_DVR_SET_FACE,
                ptrCond,
                condSize,
                null,
                IntPtr.Zero);

            Marshal.FreeHGlobal(ptrCond);

            if (handle < 0)
            {
                Console.WriteLine($"[ERROR] StartRemoteConfig SET_FACE: {CHCNetSDK.NET_DVR_GetLastError()}");
                return false;
            }

            // -------- 2) FACE_RECORD --------
            var record = new CHCNetSDK.NET_DVR_FACE_RECORD();
            record.init();
            record.dwSize = Marshal.SizeOf(record);
            Array.Copy(cardBytes, record.byCardNo, Math.Min(cardBytes.Length, record.byCardNo.Length));
            record.dwFaceLen = jpg.Length;
            record.pFaceBuffer = Marshal.AllocHGlobal(jpg.Length);
            Marshal.Copy(jpg, 0, record.pFaceBuffer, jpg.Length);

            // -------- 3) FACE_STATUS --------
            var status = new CHCNetSDK.NET_DVR_FACE_STATUS();
            status.init();
            status.dwSize = Marshal.SizeOf(status);

            IntPtr lpOutLen = Marshal.AllocHGlobal(sizeof(int));

            bool ok = false;

            try
            {
                while (true)
                {
                    int ret = CHCNetSDK.NET_DVR_SendWithRecvRemoteConfig(
                        handle,
                        ref record,
                        Marshal.SizeOf(record),
                        ref status,
                        Marshal.SizeOf(status),
                        lpOutLen);

                    if (ret == CHCNetSDK.NET_SDK_GET_NEXT_STATUS_SUCCESS)
                    {
                        ok = (status.byRecvStatus == 1);
                        break;
                    }
                    else if (ret == CHCNetSDK.NET_SDK_GET_NEXT_STATUS_NEED_WAIT)
                    {
                        Thread.Sleep(10);
                        continue;
                    }
                    else if (ret == CHCNetSDK.NET_SDK_GET_NEXT_STATUS_FINISH)
                    {
                        ok = true;
                        break;
                    }
                    else
                    {
                        ok = false;
                        break;
                    }
                }
            }
            finally
            {
                CHCNetSDK.NET_DVR_StopRemoteConfig(handle);

                if (record.pFaceBuffer != IntPtr.Zero)
                    Marshal.FreeHGlobal(record.pFaceBuffer);

                Marshal.FreeHGlobal(lpOutLen);
            }

            return ok;
        }

        public uint LastError() => CHCNetSDK.NET_DVR_GetLastError();

        // ========= CAPTURA EN VIVO DE HUELLA A ARCHIVO =========
        private bool CaptureFingerToFile(int fingerId, string filePath)
        {
            // 1) Condición de captura
            var cond = new CHCNetSDK.NET_DVR_CAPTURE_FINGERPRINT_COND();
            cond.init();
            cond.dwSize = Marshal.SizeOf(cond);
            cond.byFingerPrintPicType = 1;
            cond.byFingerNo = (byte)fingerId;

            IntPtr ptrCond = Marshal.AllocHGlobal(cond.dwSize);
            Marshal.StructureToPtr(cond, ptrCond, false);

            // 2) Iniciar captura
            int handle = CHCNetSDK.NET_DVR_StartRemoteConfig(
                UserId,
                CHCNetSDK.NET_DVR_CAPTURE_FINGERPRINT_INFO,
                ptrCond,
                cond.dwSize,
                null,
                IntPtr.Zero);

            Marshal.FreeHGlobal(ptrCond);

            if (handle < 0)
            {
                Console.WriteLine($"[ERROR] StartRemoteConfig CAP_FINGERPRINT: {CHCNetSDK.NET_DVR_GetLastError()}");
                return false;
            }

            // 3) Recibir datos de la huella
            var cfg = new CHCNetSDK.NET_DVR_CAPTURE_FINGERPRINT_CFG();
            cfg.init();
            cfg.dwSize = Marshal.SizeOf(cfg);

            bool success = false;
            bool loop = true;

            while (loop)
            {
                int dwStatus = CHCNetSDK.NET_DVR_GetNextRemoteConfig(handle, ref cfg, Marshal.SizeOf(cfg));
                switch (dwStatus)
                {
                    case CHCNetSDK.NET_SDK_GET_NEXT_STATUS_SUCCESS:
                        success = ProcessCapFingerData(ref cfg, filePath);
                        loop = false;
                        break;

                    case CHCNetSDK.NET_SDK_GET_NEXT_STATUS_NEED_WAIT:
                        Thread.Sleep(200);
                        break;

                    case CHCNetSDK.NET_SDK_GET_NEXT_STATUS_FAILED:
                        Console.WriteLine($"[ERROR] Captura falló: {CHCNetSDK.NET_DVR_GetLastError()}");
                        loop = false;
                        break;

                    case CHCNetSDK.NET_SDK_GET_NEXT_STATUS_FINISH:
                        Console.WriteLine("[INFO] Captura finalizada.");
                        loop = false;
                        break;

                    default:
                        Console.WriteLine($"[WARN] Estado desconocido: {dwStatus}");
                        loop = false;
                        break;
                }
            }

            CHCNetSDK.NET_DVR_StopRemoteConfig(handle);
            return success;
        }

        private bool ProcessCapFingerData(ref CHCNetSDK.NET_DVR_CAPTURE_FINGERPRINT_CFG cfg, string filePath)
        {
            try
            {
                // Tamaño real de la plantilla (dwFingerPrintDataSize es uint)
                int len = (int)cfg.dwFingerPrintDataSize;

                if (len <= 0 || cfg.byFingerData == null || cfg.byFingerData.Length == 0)
                {
                    Console.WriteLine("[WARN] No se recibieron datos de huella (dwFingerPrintDataSize = 0 o buffer nulo).");
                    return false;
                }

                int n = Math.Min(cfg.byFingerData.Length, len);
                byte[] buffer = new byte[n];
                Array.Copy(cfg.byFingerData, buffer, n);

                var dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllBytes(filePath, buffer);
                Console.WriteLine($"[OK] Huella capturada ({n} bytes) y guardada en {filePath}");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Al guardar huella: {ex.Message}");
                return false;
            }
        }

        // ========= API ALTO NIVEL =========

        // Captura huella en el lector y la asocia a la tarjeta (flujo en vivo, 1 paso)
        public bool CaptureAndSetFinger(string cardNo, int readerNo, int fingerId)
        {
            string tempPath = Path.Combine(AppContext.BaseDirectory, "capFingerPrint.dat");

            bool capOk = CaptureFingerToFile(fingerId, tempPath);
            if (!capOk) return false;

            byte[] data = File.ReadAllBytes(tempPath);

            bool ok = SetFinger(cardNo, readerNo, fingerId, data);

            try { File.Delete(tempPath); } catch { }

            return ok;
        }

        // Sube una plantilla de huella ya capturada (binario) y la asocia a la tarjeta
public bool SetFinger(string cardNo, int readerNo, int fingerId, byte[] template)
{
    if (UserId < 0)
    {
        Console.WriteLine("[ERROR] No hay sesión iniciada (UserId < 0).");
        return false;
    }
    if (string.IsNullOrWhiteSpace(cardNo))
        throw new ArgumentException("cardNo vacío", nameof(cardNo));

    if (template == null || template.Length == 0)
        throw new ArgumentException("template vacío", nameof(template));

    if (fingerId < 0 || fingerId > 9)
        throw new ArgumentOutOfRangeException(nameof(fingerId), "fingerId debe estar entre 0 y 9");

    // =====================================================
    // 1) CONDICIÓN PARA NET_DVR_SET_FINGERPRINT
    // =====================================================
    var cond = new CHCNetSDK.NET_DVR_FINGERPRINT_COND();
    cond.init();
    cond.dwSize = Marshal.SizeOf<CHCNetSDK.NET_DVR_FINGERPRINT_COND>();
    cond.dwFingerprintNum = 1;

    // el SDK usa bitmask para los lectores: bit (readerNo-1)
    cond.dwEnableReaderNo = 1 << (readerNo - 1);

    // dedo en SDK es 1..10, tú usas 0..9
    cond.byFingerPrintID = (byte)(fingerId + 1);

    byte[] cardBytes = Encoding.ASCII.GetBytes(cardNo);
    Array.Copy(cardBytes, cond.byCardNo, Math.Min(cardBytes.Length, cond.byCardNo.Length));

    int condSize = Marshal.SizeOf<CHCNetSDK.NET_DVR_FINGERPRINT_COND>();
    IntPtr ptrCond = Marshal.AllocHGlobal(condSize);

    try
    {
        Marshal.StructureToPtr(cond, ptrCond, false);

        int handle = CHCNetSDK.NET_DVR_StartRemoteConfig(
            UserId,
            CHCNetSDK.NET_DVR_SET_FINGERPRINT,
            ptrCond,
            condSize,
            null,
            IntPtr.Zero);

        if (handle < 0)
        {
            uint err = CHCNetSDK.NET_DVR_GetLastError();
            Console.WriteLine($"[ERROR] StartRemoteConfig SET_FINGERPRINT: {err}");
            return false;
        }

        try
        {
            // =====================================================
            // 2) REGISTRO DE HUELLA
            // =====================================================
            var rec = new CHCNetSDK.NET_DVR_FINGERPRINT_RECORD();
            rec.init();
            rec.dwSize = Marshal.SizeOf<CHCNetSDK.NET_DVR_FINGERPRINT_RECORD>();

            Array.Clear(rec.byCardNo, 0, rec.byCardNo.Length);
            Array.Copy(cardBytes, rec.byCardNo, Math.Min(cardBytes.Length, rec.byCardNo.Length));

            rec.dwEnableReaderNo = 1 << (readerNo - 1);
            rec.byFingerPrintID = (byte)(fingerId + 1); // 1..10
            rec.byFingerType = 0; // normal

            rec.dwFingerPrintLen = Math.Min(template.Length, CHCNetSDK.MAX_FINGER_PRINT_LEN);
            Array.Clear(rec.byFingerData, 0, rec.byFingerData.Length);
            Array.Copy(template, rec.byFingerData, rec.dwFingerPrintLen);

            // =====================================================
            // 3) STATUS + LLAMADA AL SDK
            // =====================================================
            var status = new CHCNetSDK.NET_DVR_FINGERPRINT_STATUS();
            status.init();
            status.dwSize = Marshal.SizeOf<CHCNetSDK.NET_DVR_FINGERPRINT_STATUS>();

            IntPtr lpOutLen = Marshal.AllocHGlobal(sizeof(int));

            try
            {
                int res = CHCNetSDK.NET_DVR_SendWithRecvRemoteConfig(
                    handle,
                    ref rec,
                    Marshal.SizeOf<CHCNetSDK.NET_DVR_FINGERPRINT_RECORD>(),
                    ref status,
                    Marshal.SizeOf<CHCNetSDK.NET_DVR_FINGERPRINT_STATUS>(),
                    lpOutLen);

                Console.WriteLine(
                    $"[DEBUG] SendWithRecvRemoteConfig ret={res}, " +
                    $"RecvStatus={status.byRecvStatus}, " +
                    $"CardReaderStatus={status.byCardReaderRecvStatus}, " +
                    $"ReaderNo={status.dwCardReaderNo}"
                );

                if (res != CHCNetSDK.NET_SDK_GET_NEXT_STATUS_SUCCESS)
                {
                    uint err = CHCNetSDK.NET_DVR_GetLastError();
                    Console.WriteLine($"[ERROR] SendWithRecvRemoteConfig: ret={res}, sdkErr={err}");
                    return false;
                }

                // Validación típica de éxito
                if (status.byRecvStatus != 0 ||
                    (status.byCardReaderRecvStatus != 1 && status.byCardReaderRecvStatus != 0))
                {
                    Console.WriteLine(
                        $"[WARN] RecvStatus={status.byRecvStatus} " +
                        $"ReaderStatus={status.byCardReaderRecvStatus} " +
                        $"ReaderNo={status.dwCardReaderNo}"
                    );
                    return false;
                }

                Console.WriteLine("[OK] Huella asignada correctamente.");
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(lpOutLen);
            }
        }
        finally
        {
            CHCNetSDK.NET_DVR_StopRemoteConfig(handle);
        }
    }
    finally
    {
        Marshal.FreeHGlobal(ptrCond);
    }
}

        // --------- NUEVO: captura plantilla y la devuelve como byte[] (2 pasos) ---------

        // Método interno que SOLO captura y devuelve la plantilla
        private byte[]? CaptureFingerprintTemplateInternal(int readerNo)
        {
            // Por ahora usamos un fingerId fijo (1) para captura
            int fingerId = 1;

            string tempPath = Path.Combine(AppContext.BaseDirectory, "capFingerPrint_capture.dat");

            bool capOk = CaptureFingerToFile(fingerId, tempPath);
            if (!capOk) return null;

            try
            {
                if (!File.Exists(tempPath)) return null;
                var data = File.ReadAllBytes(tempPath);
                return (data.Length > 0) ? data : null;
            }
            finally
            {
                try { File.Delete(tempPath); } catch { }
            }
        }

        // Usado por el minimal API: devuelve ok/err + plantilla
        public (bool ok, uint err, byte[]? template) CaptureFingerprintTemplate(int readerNo)
        {
            try
            {
                var tpl = CaptureFingerprintTemplateInternal(readerNo);
                if (tpl != null && tpl.Length > 0)
                    return (true, 0u, tpl);

                return (false, LastError(), null);
            }
            catch
            {
                return (false, 500u, null);
            }
        }
        public bool DeleteFace(string employeeNo, int readerNo)
{
    if (UserId < 0)
        return false;

    // Estructura FACE_PARAM_CTRL
    var ctrl = new CHCNetSDK.NET_DVR_FACE_PARAM_CTRL_CARDNO();
    ctrl.init();
    ctrl.dwSize = Marshal.SizeOf(ctrl);
    ctrl.byMode = 0; // 0 = borrar por cardNo

    // CARDNO = employeeNo si tú usas employeeNo como tarjeta
    byte[] cardBytes = Encoding.ASCII.GetBytes(employeeNo);
    Array.Copy(cardBytes, ctrl.struByCard.byCardNo, Math.Min(cardBytes.Length, ctrl.struByCard.byCardNo.Length));

    // Activar el lector
    ctrl.struByCard.byEnableCardReader[readerNo - 1] = 1;

    // Borrar ambos rostros (0 y 1)
    ctrl.struByCard.byFaceID[0] = 1;
    ctrl.struByCard.byFaceID[1] = 1;

    bool ok = CHCNetSDK.NET_DVR_RemoteControl(
        UserId,
        CHCNetSDK.NET_DVR_DEL_FACE_PARAM_CFG,
        ref ctrl,
        Marshal.SizeOf(ctrl)
    );

    return ok;
}


        // Recibe la plantilla (byte[]) y la guarda en el equipo para ese cardNo/fingerId
        public (bool ok, uint err) SetFingerFromTemplate(string cardNo, int readerNo, int fingerId, byte[] template)
        {
            var ok = this.SetFinger(cardNo, readerNo, fingerId, template);
            var err = this.LastError();
            return (ok, err);
        }
    }
    
}
