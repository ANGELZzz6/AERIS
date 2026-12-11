using System.Net.Sockets;
using System.Text;

namespace IslasEscritorio.Core;

public static class DvrService
{
    public static string BuildRtspUrl(DvrConfig config, int channel, bool? substreamOverride = null)
    {
        string host = (config.HostLocal ?? "").Trim();
        int port = config.PuertoRtsp <= 0 ? 554 : config.PuertoRtsp;
        string user = (config.Usuario ?? "").Trim();
        string rawPass = DvrSecretProtection.Unprotect(config.ClaveProtegida ?? "");
        bool useSubstream = substreamOverride ?? config.Subflujo;
        int subtype = useSubstream ? 1 : 0;
        int ch = channel < 1 ? 1 : channel;

        string userInfo = "";
        if (!string.IsNullOrEmpty(user))
        {
            string encUser = Uri.EscapeDataString(user);
            string encPass = Uri.EscapeDataString(rawPass);
            userInfo = $"{encUser}:{encPass}@";
        }

        return $"rtsp://{userInfo}{host}:{port}/cam/realmonitor?channel={ch}&subtype={subtype}";
    }

    public static async Task<(bool Success, string Message)> TestConnectionAsync(
        string host,
        int port,
        string user,
        string password,
        CancellationToken cancellationToken = default)
    {
        host = (host ?? "").Trim();
        if (string.IsNullOrWhiteSpace(host))
            return (false, "Por favor ingresa la dirección IP o nombre local del DVR.");

        if (port is < 1 or > 65535)
            return (false, "El puerto RTSP debe estar entre 1 y 65535.");

        try
        {
            using var client = new TcpClient();
            var connectTask = client.ConnectAsync(host, port);
            var timeoutTask = Task.Delay(3500, cancellationToken);

            var completed = await Task.WhenAny(connectTask, timeoutTask);
            if (completed != connectTask || !client.Connected)
            {
                return (false, $"No se pudo alcanzar el DVR en {host}:{port} (Tiempo de espera agotado).\nComprueba que la IP sea correcta y estés conectado a la red local.");
            }

            using var stream = client.GetStream();
            stream.ReadTimeout = 4000;
            stream.WriteTimeout = 4000;

            string uri = $"rtsp://{host}:{port}/cam/realmonitor?channel=1&subtype=1";
            string req = $"DESCRIBE {uri} RTSP/1.0\r\nCSeq: 1\r\nUser-Agent: AERIS-DVR-Probe\r\n\r\n";
            byte[] reqBytes = Encoding.UTF8.GetBytes(req);
            await stream.WriteAsync(reqBytes, cancellationToken);

            byte[] buffer = new byte[2048];
            int read = await stream.ReadAsync(buffer, cancellationToken);
            if (read <= 0)
                return (false, $"El servicio en {host}:{port} no envió respuesta RTSP.");

            string resp = Encoding.UTF8.GetString(buffer, 0, read);

            if (resp.Contains("200 OK", StringComparison.OrdinalIgnoreCase))
            {
                return (true, $"¡Conexión exitosa! El DVR en {host}:{port} respondió correctamente al canal de video RTSP.");
            }

            if (resp.Contains("401", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrEmpty(user))
                {
                    string credentials = $"{user}:{password}";
                    string base64Auth = Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials));
                    string authReq = $"DESCRIBE {uri} RTSP/1.0\r\nCSeq: 2\r\nAuthorization: Basic {base64Auth}\r\nUser-Agent: AERIS-DVR-Probe\r\n\r\n";
                    await stream.WriteAsync(Encoding.UTF8.GetBytes(authReq), cancellationToken);

                    int authRead = await stream.ReadAsync(buffer, cancellationToken);
                    if (authRead > 0)
                    {
                        string authResp = Encoding.UTF8.GetString(buffer, 0, authRead);
                        if (authResp.Contains("200 OK", StringComparison.OrdinalIgnoreCase))
                        {
                            return (true, $"¡Conexión exitosa! El DVR en {host}:{port} autenticó correctamente al usuario '{user}'.");
                        }
                        if (authResp.Contains("401", StringComparison.OrdinalIgnoreCase))
                        {
                            if (resp.Contains("Digest", StringComparison.OrdinalIgnoreCase) || authResp.Contains("Digest", StringComparison.OrdinalIgnoreCase))
                            {
                                return (true, $"¡DVR detectado en {host}:{port}! El equipo utiliza autenticación Digest de Dahua. LibVLC autenticará al usuario '{user}' al abrir el video.");
                            }
                            return (false, $"El DVR en {host}:{port} responde en RTSP, pero rechazó las credenciales del usuario '{user}' (401 No autorizado).");
                        }
                    }
                }

                return (true, $"El DVR en {host}:{port} responde en RTSP (requiere autenticación). Credenciales guardadas listas para LibVLC.");
            }

            return (true, $"Servicio RTSP activo en {host}:{port}.");
        }
        catch (SocketException ex)
        {
            return (false, $"Error de red ({ex.SocketErrorCode}): No se pudo conectar a {host}:{port}.");
        }
        catch (Exception ex)
        {
            return (false, $"Error al probar conexión con el DVR: {ex.Message}");
        }
    }
}
