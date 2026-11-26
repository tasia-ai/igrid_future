using System.Collections.Specialized;
using System.Net;
using System.Reflection;
using log4net;
using Nini.Config;
using OpenMetaverse;
using OpenMetaverse.StructuredData;
using OpenSim.Framework;
using OpenSim.Framework.Servers.HttpServer;
using OpenSim.Region.Framework.Interfaces;
using OpenSim.Region.Framework.Scenes;
using TasiaAddons.RegionLoader;
using Caps = OpenSim.Framework.Capabilities.Caps;

namespace TasiaAddons.DisplayNameCaps
{
    /// <summary>
    /// SetDisplayName and GetDisplayNames CAPS handlers backed by the
    /// Robust-owned Tasia display name table. The host user account service is
    /// never written by this module.
    /// </summary>
    public class DisplayNameModule : IDisplayNameModule, INonSharedRegionModule, ITasiaRegionFeature
    {
        private static readonly ILog m_log = LogManager.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);

        private IEventQueue m_EventQueue;
        private DisplayNameServiceClient m_client;

        protected Scene m_Scene;

        private bool m_Enabled;
        private int m_cooldownDays = 7;
        private int m_expireDays = 7;
        private int m_maxDisplayNameLength = 128;
        private bool m_requireLocalGridUser = true;

        #region INonSharedRegionModule / ITasiaRegionFeature

        public void Initialise(IConfigSource source)
        {
            IConfig config = source?.Configs?["TasiaDisplayNames"];
            if (config == null || !config.GetBoolean("Enabled", false))
            {
                m_log.Info("[TASIA DISPLAY NAMES]: Disabled. Add [TasiaDisplayNames] Enabled=true, ServiceURI and ApiKey.");
                return;
            }

            string serviceUri = config.GetString("ServiceURI", string.Empty).Trim();
            string apiKey = config.GetString("ApiKey", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(serviceUri) || string.IsNullOrWhiteSpace(apiKey))
            {
                m_log.Error("[TASIA DISPLAY NAMES]: ServiceURI and ApiKey are required. The feature is disabled to avoid writing display names into the core user table.");
                return;
            }

            m_cooldownDays = Math.Max(0, config.GetInt("CooldownDays", 7));
            m_expireDays = Math.Max(1, config.GetInt("ExpireDays", 7));
            m_maxDisplayNameLength = Math.Max(1, config.GetInt("MaxDisplayNameLength", 128));
            m_requireLocalGridUser = config.GetBoolean("RequireLocalGridUser", true);

            int timeout = Math.Max(1, config.GetInt("RequestTimeoutSeconds", 10));
            int cacheMinutes = Math.Max(0, config.GetInt("CacheMinutes", 5));

            try
            {
                m_client = new DisplayNameServiceClient(serviceUri, apiKey, timeout, cacheMinutes);
            }
            catch (Exception ex)
            {
                m_log.Error("[TASIA DISPLAY NAMES]: Could not initialize the Robust display name client. Feature disabled.", ex);
                return;
            }

            m_Enabled = true;
            m_log.InfoFormat(
                "[TASIA DISPLAY NAMES]: Enabled via {0} (CooldownDays={1}, ExpireDays={2}, RequireLocalGridUser={3}).",
                serviceUri, m_cooldownDays, m_expireDays, m_requireLocalGridUser);
        }

        public void AddRegion(Scene scene)
        {
            if (!m_Enabled)
                return;

            m_Scene = scene;
            scene.RegisterModuleInterface<IDisplayNameModule>(this);
        }

        public void RemoveRegion(Scene scene)
        {
            if (!m_Enabled)
                return;

            m_Scene = null;
        }

        public void RegionLoaded(Scene scene)
        {
            if (!m_Enabled)
                return;

            m_EventQueue = scene.RequestModuleInterface<IEventQueue>();
            if (m_EventQueue is null)
            {
                m_log.Warn("[TASIA DISPLAY NAMES]: Module disabled because IEventQueue was not found.");
                return;
            }

            // Subscribed during RegionLoaded, after core CAPS modules have
            // registered, so GetDisplayNames replaces the core handler.
            scene.EventManager.OnRegisterCaps += OnRegisterCaps;
        }

        public void PostInitialise() { }

        public void Close()
        {
            m_client?.Dispose();
            m_client = null;
            m_Enabled = false;
        }

        public string Name => "TasiaDisplayNamesModule";

        public Type ReplaceableInterface => null;

        #endregion

        #region IDisplayNameModule

        public string GetDisplayName(UUID avatar)
        {
            if (!m_Enabled || m_client == null)
                return GetLegacyName(avatar);

            DisplayNameEntry entry = m_client.Get(new[] { avatar }).FirstOrDefault();
            return entry != null && !string.IsNullOrWhiteSpace(entry.DisplayName)
                ? entry.DisplayName
                : GetLegacyName(avatar);
        }

        #endregion

        private void OnRegisterCaps(UUID agentID, Caps caps)
        {
            if (!m_requireLocalGridUser || m_Scene.UserManagementModule.IsLocalGridUser(agentID))
            {
                caps.RegisterSimpleHandler("SetDisplayName",
                    new SimpleStreamHandler("/" + UUID.Random(), (req, resp) => SetDisplayName(agentID, req, resp)));
                caps.RegisterSimpleHandler("GetDisplayNames",
                    new SimpleStreamHandler("/" + UUID.Random(), (req, resp) => GetDisplayNames(agentID, req, resp)));
            }
        }

        private void SetDisplayName(UUID agentId, IOSHttpRequest httpRequest, IOSHttpResponse httpResponse)
        {
            if (httpRequest.HttpMethod != "POST")
            {
                httpResponse.StatusCode = (int)HttpStatusCode.NotFound;
                return;
            }

            ScenePresence sp = m_Scene.GetScenePresence(agentId);
            if (sp == null || sp.IsDeleted)
            {
                httpResponse.StatusCode = (int)HttpStatusCode.Gone;
                return;
            }

            if (sp.IsInTransit && !sp.IsInLocalTransit)
            {
                httpResponse.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
                httpResponse.AddHeader("Retry-After", "30");
                return;
            }

            if (m_client == null)
            {
                sp.ControllingClient.SendAlertMessage("Display name service is unavailable.");
                httpResponse.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
                return;
            }

            UserData userData = m_Scene.UserManagementModule.GetUserData(agentId);
            DisplayNameEntry current = m_client.Get(new[] { agentId }).FirstOrDefault();
            if (current != null && current.UpdatedAtUtc.AddDays(m_cooldownDays) > DateTime.UtcNow)
            {
                sp.ControllingClient.SendAlertMessage(
                    $"You can only change your display name once every {m_cooldownDays} day(s)!");
                return;
            }

            if (httpRequest.InputStream == null || !httpRequest.InputStream.CanRead)
            {
                httpResponse.StatusCode = (int)HttpStatusCode.BadRequest;
                return;
            }

            OSDMap request = OSDParser.DeserializeLLSDXml(httpRequest.InputStream) as OSDMap;
            if (request == null || !request.ContainsKey("display_name") ||
                request["display_name"] is not OSDArray names || names.Count < 2)
            {
                httpResponse.StatusCode = (int)HttpStatusCode.BadRequest;
                return;
            }

            string oldName = !string.IsNullOrWhiteSpace(current?.DisplayName)
                ? current.DisplayName
                : userData?.LegacyName ?? string.Empty;
            string newName = names[1].AsString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(newName))
                newName = string.Empty;

            if (newName.Length > m_maxDisplayNameLength)
            {
                sp.ControllingClient.SendAlertMessage(
                    $"Display names may not exceed {m_maxDisplayNameLength} characters.");
                httpResponse.StatusCode = (int)HttpStatusCode.BadRequest;
                return;
            }

            DateTime expiresAt = DateTime.UtcNow.AddDays(m_expireDays);
            DisplayNameEntry saved;
            try
            {
                saved = m_client.Set(agentId, newName, expiresAt);
            }
            catch (Exception ex)
            {
                m_log.ErrorFormat("[TASIA DISPLAY NAMES]: Failed to store display name for {0}: {1}", agentId, ex.Message);
                sp.ControllingClient.SendAlertMessage("Failed to update display name.");
                httpResponse.StatusCode = (int)HttpStatusCode.InternalServerError;
                return;
            }

            if (userData != null)
            {
                userData.DisplayName = saved.DisplayName;
                userData.NameChanged = saved.UpdatedAtUtc;
            }
            else
            {
                userData = new UserData
                {
                    Id = agentId,
                    FirstName = sp.Firstname,
                    LastName = sp.Lastname,
                    DisplayName = saved.DisplayName,
                    NameChanged = saved.UpdatedAtUtc
                };
            }

            bool resetting = string.IsNullOrWhiteSpace(saved.DisplayName);
            if (resetting)
                m_log.InfoFormat("[TASIA DISPLAY NAMES]: {0} {1} reset their display name", userData.FirstName, userData.LastName);
            else
                m_log.InfoFormat("[TASIA DISPLAY NAMES]: {0} {1} changed their display name to {2}", userData.FirstName, userData.LastName, saved.DisplayName);

            DateTime nextUpdate = saved.UpdatedAtUtc.AddDays(m_cooldownDays);
            OSD update = FormatDisplayNameUpdate(oldName, userData, nextUpdate, saved.ExpiresAtUtc);
            m_Scene.ForEachClient(client => m_EventQueue.Enqueue(update, client.AgentId));
            SendSetDisplayNameReply(userData, nextUpdate, saved.ExpiresAtUtc);

            httpResponse.ContentType = "application/llsd+xml";
            httpResponse.RawBuffer = Utils.StringToBytes("<llsd><undef/></llsd>");
            httpResponse.StatusCode = (int)HttpStatusCode.OK;
        }

        private void GetDisplayNames(UUID agentId, IOSHttpRequest httpRequest, IOSHttpResponse httpResponse)
        {
            if (httpRequest.HttpMethod != "GET")
            {
                httpResponse.StatusCode = (int)HttpStatusCode.NotFound;
                return;
            }

            ScenePresence sp = m_Scene.GetScenePresence(agentId);
            if (sp == null || sp.IsDeleted)
            {
                httpResponse.StatusCode = (int)HttpStatusCode.Gone;
                return;
            }

            if (sp.IsInTransit && !sp.IsInLocalTransit)
            {
                httpResponse.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
                httpResponse.AddHeader("Retry-After", "30");
                return;
            }

            NameValueCollection query = httpRequest.QueryString;
            string[] ids = query?.GetValues("ids") ?? Array.Empty<string>();
            var agents = new OSDArray();

            if (ids.Length > 0)
            {
                var parsedIds = new List<UUID>();
                foreach (string raw in ids)
                {
                    if (UUID.TryParse(raw, out UUID id) && id != UUID.Zero)
                        parsedIds.Add(id);
                }

                Dictionary<UUID, DisplayNameEntry> entries = m_client == null
                    ? new Dictionary<UUID, DisplayNameEntry>()
                    : m_client.Get(parsedIds).ToDictionary(entry => entry.UserId);

                List<UserData> users = m_Scene.UserManagementModule.GetKnownUsers(ids, m_Scene.RegionInfo.ScopeID);
                if (users != null)
                {
                    foreach (UserData user in users)
                    {
                        if (string.IsNullOrEmpty(user.FirstName) || user.FirstName.Equals("Unkown"))
                            continue;

                        entries.TryGetValue(user.Id, out DisplayNameEntry entry);
                        bool isDefault = entry == null || string.IsNullOrWhiteSpace(entry.DisplayName);
                        string displayName = isDefault ? user.LegacyName : entry.DisplayName;
                        DateTime nextUpdate = (entry?.UpdatedAtUtc ?? user.NameChanged).AddDays(m_cooldownDays);
                        DateTime expires = entry?.ExpiresAtUtc ?? DateTime.UtcNow.AddDays(1);

                        var agent = new OSDMap
                        {
                            ["username"] = OSD.FromString(user.LowerUsername),
                            ["display_name"] = OSD.FromString(displayName),
                            ["display_name_next_update"] = OSD.FromDate(nextUpdate),
                            ["display_name_expires"] = OSD.FromDate(expires),
                            ["legacy_first_name"] = OSD.FromString(user.FirstName),
                            ["legacy_last_name"] = OSD.FromString(user.LastName),
                            ["id"] = OSD.FromUUID(user.Id),
                            ["is_display_name_default"] = OSD.FromBoolean(isDefault)
                        };
                        agents.Add(agent);
                    }
                }
            }

            var response = new OSDMap { ["agents"] = agents };
            httpResponse.ContentType = "application/llsd+xml";
            httpResponse.RawBuffer = Utils.StringToBytes(OSDParser.SerializeLLSDXmlString(response));
            httpResponse.StatusCode = (int)HttpStatusCode.OK;
        }

        private string GetLegacyName(UUID avatar)
        {
            try
            {
                return m_Scene?.UserManagementModule?.GetUserData(avatar)?.LegacyName ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        public OSD FormatDisplayNameUpdate(string oldName, UserData userData, DateTime nextUpdate, DateTime expiresAt)
        {
            var agentData = new OSDMap
            {
                ["display_name"] = OSD.FromString(userData.ViewerDisplayName),
                ["display_name_expires"] = OSD.FromDate(expiresAt),
                ["id"] = OSD.FromUUID(userData.Id),
                ["is_display_name_default"] = OSD.FromBoolean(userData.IsNameDefault),
                ["legacy_first_name"] = OSD.FromString(userData.FirstName),
                ["legacy_last_name"] = OSD.FromString(userData.LastName),
                ["username"] = OSD.FromString(userData.Username),
                ["display_name_next_update"] = OSD.FromDate(nextUpdate)
            };

            var body = new OSDMap
            {
                ["agent"] = agentData,
                ["agent_id"] = OSD.FromString(userData.Id.ToString()),
                ["old_display_name"] = OSD.FromString(oldName)
            };

            return new OSDMap
            {
                ["body"] = body,
                ["message"] = OSD.FromString("DisplayNameUpdate")
            };
        }

        public void SendSetDisplayNameReply(UserData nameInfo, DateTime nextUpdate, DateTime expiresAt)
        {
            var content = new OSDMap
            {
                ["display_name"] = OSD.FromString(nameInfo.ViewerDisplayName),
                ["display_name_expires"] = OSD.FromDate(expiresAt),
                ["display_name_next_update"] = OSD.FromDate(nextUpdate),
                ["id"] = OSD.FromUUID(nameInfo.Id),
                ["is_display_name_default"] = OSD.FromBoolean(nameInfo.IsNameDefault),
                ["legacy_first_name"] = OSD.FromString(nameInfo.FirstName),
                ["legacy_last_name"] = OSD.FromString(nameInfo.LastName),
                ["username"] = OSD.FromString(nameInfo.LowerUsername)
            };

            var body = new OSDMap
            {
                ["content"] = content,
                ["reason"] = OSD.FromString("OK"),
                ["status"] = OSD.FromInteger(200)
            };

            var reply = new OSDMap
            {
                ["body"] = body,
                ["message"] = OSD.FromString("SetDisplayNameReply")
            };

            m_EventQueue.Enqueue((OSD)reply, nameInfo.Id);
        }
    }
}
