/*
 * Copyright (c) 2006-2016, openmetaverse.co
 * Copyright (c) 2025, Sjofn LLC.
 * All rights reserved.
 *
 * - Redistribution and use in source and binary forms, with or without
 *   modification, are permitted provided that the following conditions are met:
 *
 * - Redistributions of source code must retain the above copyright notice, this
 *   list of conditions and the following disclaimer.
 * - Neither the name of the openmetaverse.co nor the names
 *   of its contributors may be used to endorse or promote products derived from
 *   this software without specific prior written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
 * AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
 * IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE
 * LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
 * CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
 * SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
 * CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
 * POSSIBILITY OF SUCH DAMAGE.
 */

using LibreMetaverse.Assets;
using LibreMetaverse.Interfaces;
using LibreMetaverse.Messages.Linden;
using LibreMetaverse.Packets;
using LibreMetaverse.StructuredData;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LibreMetaverse
{
    /// <summary>
    /// Estate level administration and utilities
    /// </summary>
    public class EstateTools : IDisposable
    {
        private readonly GridClient Client;
        // Stored event callback so it can be unregistered later
        private readonly Caps.EventQueueCallback m_LandStatCapsCallback;
        private readonly Caps.EventQueueCallback m_SimConsoleResponseCallback;
        private bool disposed = false;

        /// <summary>Textures for each of the four terrain height levels</summary>
        public GroundTextureSettings GroundTextures;

        /// <summary>Upper/lower texture boundaries for each corner of the sim</summary>
        public GroundTextureHeightSettings GroundTextureLimits;

        /// <summary>
        /// Constructor for EstateTools class
        /// </summary>
        /// <param name="client"></param>
        public EstateTools(GridClient client)
        {
            GroundTextures = new GroundTextureSettings();
            GroundTextureLimits = new GroundTextureHeightSettings();

            Client = client;
            Client.Network.RegisterCallback(PacketType.LandStatReply, LandStatReplyHandler);
            Client.Network.RegisterCallback(PacketType.EstateOwnerMessage, EstateOwnerMessageHandler);
            Client.Network.RegisterCallback(PacketType.EstateCovenantReply, EstateCovenantReplyHandler);

            // Store the delegate instance so we can unregister the same instance on dispose
            m_LandStatCapsCallback = new Caps.EventQueueCallback(LandStatCapsReplyHandler);
            Client.Network.RegisterEventCallback("LandStatReply", m_LandStatCapsCallback);

            m_SimConsoleResponseCallback = new Caps.EventQueueCallback(SimConsoleResponseHandler);
            Client.Network.RegisterEventCallback("SimConsoleResponse", m_SimConsoleResponseCallback);
        }

        #region Enums
        public enum RegionMaturity
        {
            PG = 13,
            Mature = 21,
            Adult = 42
        }

        /// <summary>Used in the ReportType field of a LandStatRequest</summary>
        public enum LandStatReportType
        {
            TopScripts = 0,
            TopColliders = 1
        }

        /// <summary>Used by EstateOwnerMessage packets</summary>
        public enum EstateAccessDelta : uint
        {
            BanUser = 64,
            BanUserAllEstates = 66,
            UnbanUser = 128,
            UnbanUserAllEstates = 130,
            AddManager = 256,
            AddManagerAllEstates = 257,
            RemoveManager = 512,
            RemoveManagerAllEstates = 513,
            AddUserAsAllowed = 4,
            AddAllowedAllEstates = 6,
            RemoveUserAsAllowed = 8,
            RemoveUserAllowedAllEstates = 10,
            AddGroupAsAllowed = 16,
            AddGroupAllowedAllEstates = 18,
            RemoveGroupAsAllowed = 32,
            RemoveGroupAllowedAllEstates = 34
        }

        /// <summary>Used by EstateOwnerMessage packets</summary>
        public enum EstateAccessReplyDelta : uint
        {
            AllowedUsers = 17,
            AllowedGroups = 18,
            EstateBans = 20,
            EstateManagers = 24
        }

        /// <summary>
        /// 
        /// </summary>
        [Flags]
        public enum EstateReturnFlags : uint
        {
            /// <summary>No flags set</summary>
            None = 2,
            /// <summary>Only return targets scripted objects</summary>
            ReturnScripted = 6,
            /// <summary>Only return targets objects if on others land</summary>
            ReturnOnOthersLand = 3,
            /// <summary>Returns target's scripted objects and objects on other parcels</summary>
            ReturnScriptedAndOnOthers = 7
        }

        #endregion

        #region Structs
        /// <summary>Ground texture settings for each corner of the region</summary>
        // TODO: maybe move this class to the Simulator object and implement it there too        
        public struct GroundTextureSettings
        {
            public UUID Low;
            public UUID MidLow;
            public UUID MidHigh;
            public UUID High;
        }

        /// <summary>Used by GroundTextureHeightSettings</summary>
        public struct GroundTextureHeight
        {
            public float Low;
            public float High;
        }

        /// <summary>The high and low texture thresholds for each corner of the sim</summary>
        public struct GroundTextureHeightSettings
        {
            public GroundTextureHeight SW;
            public GroundTextureHeight NW;
            public GroundTextureHeight SE;
            public GroundTextureHeight NE;
        }
        #endregion

        #region Event delegates, Raise Events

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<TopCollidersReplyEventArgs>? m_TopCollidersReply;

        /// <summary>Raises the TopCollidersReply event</summary>
        /// <param name="e">A TopCollidersReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnTopCollidersReply(TopCollidersReplyEventArgs e)
        {
            var handler = m_TopCollidersReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_TopCollidersReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<TopCollidersReplyEventArgs> TopCollidersReply
        {
            add { lock (m_TopCollidersReply_Lock) { m_TopCollidersReply += value; } }
            remove { lock (m_TopCollidersReply_Lock) { m_TopCollidersReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<TopScriptsReplyEventArgs>? m_TopScriptsReply;

        /// <summary>Raises the TopScriptsReply event</summary>
        /// <param name="e">A TopScriptsReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnTopScriptsReply(TopScriptsReplyEventArgs e)
        {
            var handler = m_TopScriptsReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_TopScriptsReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<TopScriptsReplyEventArgs> TopScriptsReply
        {
            add { lock (m_TopScriptsReply_Lock) { m_TopScriptsReply += value; } }
            remove { lock (m_TopScriptsReply_Lock) { m_TopScriptsReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<EstateUsersReplyEventArgs>? m_EstateUsersReply;

        /// <summary>Raises the EstateUsersReply event</summary>
        /// <param name="e">A EstateUsersReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnEstateUsersReply(EstateUsersReplyEventArgs e)
        {
            var handler = m_EstateUsersReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EstateUsersReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<EstateUsersReplyEventArgs> EstateUsersReply
        {
            add { lock (m_EstateUsersReply_Lock) { m_EstateUsersReply += value; } }
            remove { lock (m_EstateUsersReply_Lock) { m_EstateUsersReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<EstateGroupsReplyEventArgs>? m_EstateGroupsReply;

        /// <summary>Raises the EstateGroupsReply event</summary>
        /// <param name="e">A EstateGroupsReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnEstateGroupsReply(EstateGroupsReplyEventArgs e)
        {
            var handler = m_EstateGroupsReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EstateGroupsReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<EstateGroupsReplyEventArgs> EstateGroupsReply
        {
            add { lock (m_EstateGroupsReply_Lock) { m_EstateGroupsReply += value; } }
            remove { lock (m_EstateGroupsReply_Lock) { m_EstateGroupsReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<EstateManagersReplyEventArgs>? m_EstateManagersReply;

        /// <summary>Raises the EstateManagersReply event</summary>
        /// <param name="e">A EstateManagersReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnEstateManagersReply(EstateManagersReplyEventArgs e)
        {
            var handler = m_EstateManagersReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EstateManagersReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<EstateManagersReplyEventArgs> EstateManagersReply
        {
            add { lock (m_EstateManagersReply_Lock) { m_EstateManagersReply += value; } }
            remove { lock (m_EstateManagersReply_Lock) { m_EstateManagersReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<EstateExperienceReplyEventArgs>? m_EstateExperienceReply;

        /// <summary>Raises the EstateExperienceReply event</summary>
        /// <param name="e">A EstateExperienceReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnEstateExperienceReply(EstateExperienceReplyEventArgs e)
        {
            var handler = m_EstateExperienceReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EstateExperienceReply_Lock = new object();

        /// <summary>Raised when the data server responds to a request for the estate's
        /// key/trusted/allowed/blocked experience lists (Region/Estate &gt; Experiences tab).</summary>
        public event EventHandler<EstateExperienceReplyEventArgs> EstateExperienceReply
        {
            add { lock (m_EstateExperienceReply_Lock) { m_EstateExperienceReply += value; } }
            remove { lock (m_EstateExperienceReply_Lock) { m_EstateExperienceReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<EstateBansReplyEventArgs>? m_EstateBansReply;

        /// <summary>Raises the EstateBansReply event</summary>
        /// <param name="e">A EstateBansReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnEstateBansReply(EstateBansReplyEventArgs e)
        {
            var handler = m_EstateBansReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EstateBansReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<EstateBansReplyEventArgs> EstateBansReply
        {
            add { lock (m_EstateBansReply_Lock) { m_EstateBansReply += value; } }
            remove { lock (m_EstateBansReply_Lock) { m_EstateBansReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<EstateCovenantReplyEventArgs>? m_EstateCovenantReply;

        /// <summary>Raises the EstateCovenantReply event</summary>
        /// <param name="e">A EstateCovenantReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnEstateCovenantReply(EstateCovenantReplyEventArgs e)
        {
            var handler = m_EstateCovenantReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EstateCovenantReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<EstateCovenantReplyEventArgs> EstateCovenantReply
        {
            add { lock (m_EstateCovenantReply_Lock) { m_EstateCovenantReply += value; } }
            remove { lock (m_EstateCovenantReply_Lock) { m_EstateCovenantReply -= value; } }
        }

        /// <summary>The event subscribers. null if no subscribers</summary>
        private EventHandler<EstateUpdateInfoReplyEventArgs>? m_EstateUpdateInfoReply;

        /// <summary>Raises the EstateUpdateInfoReply event</summary>
        /// <param name="e">A EstateUpdateInfoReplyEventArgs object containing the
        /// data returned from the data server</param>
        protected virtual void OnEstateUpdateInfoReply(EstateUpdateInfoReplyEventArgs e)
        {
            var handler = m_EstateUpdateInfoReply;
            handler?.Invoke(this, e);
        }

        /// <summary>Thread sync lock object</summary>
        private readonly object m_EstateUpdateInfoReply_Lock = new object();

        /// <summary>Raised when the data server responds to a <see cref="LandStatRequest"/> request.</summary>
        public event EventHandler<EstateUpdateInfoReplyEventArgs> EstateUpdateInfoReply
        {
            add { lock (m_EstateUpdateInfoReply_Lock) { m_EstateUpdateInfoReply += value; } }
            remove { lock (m_EstateUpdateInfoReply_Lock) { m_EstateUpdateInfoReply -= value; } }
        }
        #endregion

        #region Public Methods
        /// <summary>
        /// Requests estate information such as top scripts and colliders
        /// </summary>
        /// <param name="parcelLocalID"></param>
        /// <param name="reportType"></param>
        /// <param name="requestFlags"></param>
        /// <param name="filter"></param>
        public void LandStatRequest(int parcelLocalID, LandStatReportType reportType, uint requestFlags, string filter)
        {
            var p = new LandStatRequestPacket
            {
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID
                },
                RequestData =
                {
                    Filter = Utils.StringToBytes(filter),
                    ParcelLocalID = parcelLocalID,
                    ReportType = (uint)reportType,
                    RequestFlags = requestFlags
                }
            };
            Client.Network.SendPacket(p);
        }

        /// <summary>Requests estate settings, including estate manager and access/ban lists</summary>
        public void RequestInfo()
        {
            EstateOwnerMessage("getinfo", "");
        }

        /// <summary>Requests the "Top Scripts" list for the current region</summary>
        public void RequestTopScripts()
        {
            //EstateOwnerMessage("scripts", "");
            LandStatRequest(0, LandStatReportType.TopScripts, 0, "");
        }

        /// <summary>Requests the "Top Colliders" list for the current region</summary>
        public void RequestTopColliders()
        {
            //EstateOwnerMessage("colliders", "");
            LandStatRequest(0, LandStatReportType.TopColliders, 0, "");
        }

        /// <summary>
        /// Set several estate specific configuration variables
        /// </summary>
        /// <param name="WaterHeight">The Height of the water level over the entire estate. Defaults to 20</param>
        /// <param name="TerrainRaiseLimit">The maximum height change allowed above the baked terrain. Defaults to 4</param>
        /// <param name="TerrainLowerLimit">The minimum height change allowed below the baked terrain. Defaults to -4</param>
        /// <param name="UseEstateSun">true to use</param>
        /// <param name="FixedSun">if True forces the sun position to the position in SunPosition</param>
        /// <param name="SunPosition">The current position of the sun on the estate, or when FixedSun is true the static position
        /// the sun will remain. <remarks>6.0 = Sunrise, 30.0 = Sunset</remarks></param>
        public void SetTerrainVariables(float WaterHeight, float TerrainRaiseLimit,
            float TerrainLowerLimit, bool UseEstateSun, bool FixedSun, float SunPosition)
        {
            var simVariables = new List<string>
            {
                WaterHeight.ToString(Utils.EnUsCulture),
                TerrainRaiseLimit.ToString(Utils.EnUsCulture),
                TerrainLowerLimit.ToString(Utils.EnUsCulture),
                UseEstateSun ? "Y" : "N",
                FixedSun ? "Y" : "N",
                SunPosition.ToString(Utils.EnUsCulture),
                "Y", //Not used?
                "N", //Not used?
                "0.00" //Also not used?
            };
            EstateOwnerMessage("setregionterrain", simVariables);
        }

        /// <summary>
        /// Request return of objects owned by specified avatar 
        /// </summary>
        /// <param name="Target">The Agents <see cref="UUID"/> owning the primitives to return</param>
        /// <param name="flag">specify the coverage and type of objects to be included in the return</param>
        /// <param name="EstateWide">true to perform return on entire estate</param>
        public void SimWideReturn(UUID Target, EstateReturnFlags flag, bool EstateWide)
        {
            if (EstateWide)
            {
                var param = new List<string>
                {
                    flag.ToString(),
                    Target.ToString()
                };
                EstateOwnerMessage("estateobjectreturn", param);
            }
            else
            {
                var simDelete = new SimWideDeletesPacket
                {
                    AgentData =
                    {
                        AgentID = Client.Self.AgentID,
                        SessionID = Client.Self.SessionID
                    },
                    DataBlock =
                    {
                        TargetID = Target,
                        Flags = (uint)flag
                    }
                };
                Client.Network.SendPacket(simDelete);
            }
        }

        /// <summary>Used for setting and retrieving various estate panel settings; a single-parameter
        /// convenience overload of <see cref="EstateOwnerMessage(string, List{string})"/></summary>
        /// <param name="method">EstateOwnerMessage Method field</param>
        /// <param name="param">The single parameter to include</param>
        public void EstateOwnerMessage(string method, string param)
        {
            var listParams = new List<string> { param };
            EstateOwnerMessage(method, listParams);
        }

        /// <summary>
        /// Used for setting and retrieving various estate panel settings
        /// </summary>
        /// <param name="method">EstateOwnerMessage Method field</param>
        /// <param name="listParams">List of parameters to include</param>
        public void EstateOwnerMessage(string method, List<string> listParams)
        {
            var estate = new EstateOwnerMessagePacket
            {
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID,
                    TransactionID = UUID.Zero
                },
                MethodData =
                {
                    Invoice = UUID.Random(),
                    Method = Utils.StringToBytes(method)
                },
                ParamList = new EstateOwnerMessagePacket.ParamListBlock[listParams.Count]
            };
            for (var i = 0; i < listParams.Count; i++)
            {
                estate.ParamList[i] = new EstateOwnerMessagePacket.ParamListBlock
                {
                    Parameter = Utils.StringToBytes(listParams[i])
                };
            }
            Client.Network.SendPacket((Packet)estate);
        }

        /// <summary>
        /// Kick an avatar from an estate
        /// </summary>
        /// <param name="userID">Key of Agent to remove</param>
        public void KickUser(UUID userID)
        {
            EstateOwnerMessage("kickestate", userID.ToString());
        }

        /// <summary>
        /// Ban an avatar from an estate</summary>
        /// <param name="userID">Key of Agent to remove</param>
        /// <param name="allEstates">Ban user from this estate and all others owned by the estate owner</param>
        public void BanUser(UUID userID, bool allEstates)
        {
            var listParams = new List<string>();
            var flag = allEstates ? (uint)EstateAccessDelta.BanUserAllEstates : (uint)EstateAccessDelta.BanUser;
            listParams.Add(Client.Self.AgentID.ToString());
            listParams.Add(flag.ToString());
            listParams.Add(userID.ToString());
            EstateOwnerMessage("estateaccessdelta", listParams);
        }

        /// <summary>Unban an avatar from an estate</summary>
        /// <param name="userID">Key of Agent to remove</param>
        ///  /// <param name="allEstates">Unban user from this estate and all others owned by the estate owner</param>
        public void UnbanUser(UUID userID, bool allEstates)
        {
            var listParams = new List<string>();
            var flag = allEstates ? (uint)EstateAccessDelta.UnbanUserAllEstates : (uint)EstateAccessDelta.UnbanUser;
            listParams.Add(Client.Self.AgentID.ToString());
            listParams.Add(flag.ToString());
            listParams.Add(userID.ToString());
            EstateOwnerMessage("estateaccessdelta", listParams);
        }

        /// <summary>
        /// Send a message dialog to everyone in an entire estate
        /// </summary>
        /// <param name="message">Message to send all users in the estate</param>
        public void EstateMessage(string message)
        {
            var listParams = new List<string>
            {
                Client.Self.Name, message
            };
            EstateOwnerMessage("instantmessage", listParams);
        }

        /// <summary>
        /// Send a message dialog to everyone in a simulator
        /// </summary>
        /// <param name="message">Message to send all users in the simulator</param>
        public void SimulatorMessage(string message)
        {
            var listParams = new List<string>
            {
                "-1",
                "-1",
                Client.Self.AgentID.ToString(),
                Client.Self.Name,
                message
            };
            EstateOwnerMessage("simulatormessage", listParams);
        }

        /// <summary>
        /// Send an avatar back to their home location
        /// </summary>
        /// <param name="pest">Key of avatar to send home</param>
        public void TeleportHomeUser(UUID pest)
        {
            var listParams = new List<string>
            {
                Client.Self.AgentID.ToString(),
                pest.ToString()
            };
            EstateOwnerMessage("teleporthomeuser", listParams);
        }

        /// <summary>
        /// Begin the region restart process
        /// </summary>
        public void RestartRegion()
        {
            RestartRegion(120);
        }
        public void RestartRegion(int delay)
        {
            if (delay < 30) delay = 30;
            else if (delay > 240) delay = 240;
            EstateOwnerMessage("restart", delay.ToString());
        }

        /// <summary>
        /// Cancels a region restart
        /// </summary>
        public void CancelRestart()
        {
            EstateOwnerMessage("restart", "-1");
        }

        /// <summary>
        /// Async-first variant of SetRegionInfo. Awaits capability call and falls back to UDP if necessary.
        /// </summary>
        public async Task SetRegionInfoAsync(bool blockTerraform, bool blockFly, bool blockFlyOver, bool allowDamage,
            bool allowLandResell, bool restrictPushing, bool allowParcelJoinDivide, float agentLimit, float objectBonus,
            bool blockParcelSearch, RegionMaturity maturity)
        {
            if (Client.Network.CurrentSim?.Caps?.CapabilityURI("DispatchRegionInfo") == null
                || !await SetRegionInfoHttp(blockTerraform, blockFly, blockFlyOver, allowDamage, allowLandResell, restrictPushing,
                    allowParcelJoinDivide, agentLimit, objectBonus, blockParcelSearch, maturity).ConfigureAwait(false))
            {
                Logger.Info("Falling back to LLUDP SetRegionInfo");
                SetRegionInfoUdp(blockTerraform, blockFly, allowDamage, allowLandResell, restrictPushing,
                    allowParcelJoinDivide, agentLimit, objectBonus, maturity);
            }
        }
        
        private async Task<bool> SetRegionInfoHttp(bool blockTerraform, bool blockFly, bool blockFlyOver, bool allowDamage, 
            bool allowLandResell, bool restrictPushing, bool allowParcelJoinDivide, float agentLimit, float objectBonus, 
            bool blockParcelSearch, RegionMaturity maturity)
        {
            var uri = Client.Network.CurrentSim?.Caps?.CapabilityURI("DispatchRegionInfo");
            if (uri != null)
            {
                var req = new OSDMap
                {
                    ["block_terraform"] = blockTerraform,
                    ["block_fly"] = blockFly,
                    ["block_fly_over"] = blockFlyOver,
                    ["allow_damage"] = allowDamage,
                    ["allow_land_resell"] = allowLandResell,
                    ["agent_limit"] = agentLimit,
                    ["prim_bonus"] = objectBonus,
                    ["sim_access"] = maturity.ToString("D"),
                    ["restrict_pushobject"] = restrictPushing,
                    ["allow_parcel_changes"] = allowParcelJoinDivide,
                    ["block_parcel_search"] = blockParcelSearch
                };
                using (var content = new StringContent(OSDParser.SerializeLLSDXmlString(req), Encoding.UTF8,
                           HttpCapsClient.LLSD_XML))
                {
                    using (var reply = await Client.HttpCapsClient.PostAsync(uri, content))
                    {
                        if (reply.IsSuccessStatusCode)
                        {
                            return true;
                        }

                        Logger.Warn($"Failed to set region info via capability: {reply.ReasonPhrase}");
                    }
                }
            }
            return false;
        }
        
        /// <summary>Estate panel "Region" tab settings</summary>
        public void SetRegionInfoUdp(bool blockTerraform, bool blockFly, bool allowDamage, bool allowLandResell, 
            bool restrictPushing, bool allowParcelJoinDivide, float agentLimit, float objectBonus, RegionMaturity maturity)
        {
            var listParams = new List<string>
            {
                blockTerraform ? "Y" : "N",
                blockFly ? "Y" : "N",
                allowDamage ? "Y" : "N",
                allowLandResell ? "Y" : "N",
                agentLimit.ToString(CultureInfo.InvariantCulture),
                objectBonus.ToString(CultureInfo.InvariantCulture),
                maturity.ToString("D"),
                restrictPushing ? "Y" : "N",
                allowParcelJoinDivide ? "Y" : "N"
            };
            EstateOwnerMessage("setregioninfo", listParams);
        }

        /// <summary>Estate panel "Debug" tab settings</summary>
        public void SetRegionDebug(bool disableScripts, bool disableCollisions, bool disablePhysics)
        {
            var listParams = new List<string>
            {
                disableScripts ? "Y" : "N",
                disableCollisions ? "Y" : "N",
                disablePhysics ? "Y" : "N"
            };
            EstateOwnerMessage("setregiondebug", listParams);
        }

        /// <summary>Used for setting the region's terrain textures for its four height levels</summary>
        /// <param name="low"></param>
        /// <param name="midLow"></param>
        /// <param name="midHigh"></param>
        /// <param name="high"></param>
        public void SetRegionTerrain(UUID low, UUID midLow, UUID midHigh, UUID high)
        {
            var listParams = new List<string>
            {
                "0 " + low,
                "1 " + midLow,
                "2 " + midHigh,
                "3 " + high
            };
            EstateOwnerMessage("texturedetail", listParams);
            EstateOwnerMessage("texturecommit", "");
        }

        /// <summary>Used for setting sim terrain texture heights</summary> 
        public void SetRegionTerrainHeights(float lowSW, float highSW, float lowNW, float highNW, float lowSE, float highSE, float lowNE, float highNE)
        {
            var listParams = new List<string>
            {
                "0 " + lowSW.ToString(Utils.EnUsCulture) + " " + highSW.ToString(Utils.EnUsCulture), //SW low-high 
                "1 " + lowNW.ToString(Utils.EnUsCulture) + " " + highNW.ToString(Utils.EnUsCulture), //NW low-high 
                "2 " + lowSE.ToString(Utils.EnUsCulture) + " " + highSE.ToString(Utils.EnUsCulture), //SE low-high 
                "3 " + lowNE.ToString(Utils.EnUsCulture) + " " + highNE.ToString(Utils.EnUsCulture) //NE low-high 
            };
            EstateOwnerMessage("textureheights", listParams);
            EstateOwnerMessage("texturecommit", "");
        }

        /// <summary>Requests the estate covenant</summary>
        public void RequestCovenant()
        {
            var req = new EstateCovenantRequestPacket
            {
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID
                }
            };
            Client.Network.SendPacket(req);
        }

        /// <summary>
        /// Requests Estate Covenant notecard from <see cref="Client.Network.CurrentSim" /> asset service.
        /// </summary>
        /// <param name="covenantId">Asset UUID for estate covenant notecard</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The notecard asset on success, null on failure</returns>
        public Task<Asset?> RequestCovenantNotecardAsync(UUID covenantId, CancellationToken cancellationToken = default)
        {
            var sim = Client.Network.CurrentSim;
            if (sim == null)
            {
                Logger.Warn("Cannot request covenant notecard: no current simulator available", Client);
                return Task.FromResult<Asset?>(null);
            }
            return RequestCovenantNotecardAsync(covenantId, sim, cancellationToken);
        }

        /// <summary>
        /// Requests Estate Covenant notecard from asset service.
        /// </summary>
        /// <param name="covenantId">Asset UUID for estate covenant notecard</param>
        /// <param name="simulator">Simulator to request from</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The notecard asset on success, null on failure</returns>
        public Task<Asset?> RequestCovenantNotecardAsync(UUID covenantId, Simulator simulator, CancellationToken cancellationToken = default)
        {
            var tcs = new TaskCompletionSource<Asset?>(TaskCreationOptions.RunContinuationsAsynchronously);
            cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
            var transfer = new AssetDownload
            {
                ID = UUID.Random(),
                AssetID = covenantId,
                AssetType = AssetType.Notecard,
                Priority = 101.0f,
                Channel = ChannelType.Asset,
                Source = SourceType.SimEstate,
                Simulator = simulator,
                Callback = (t, asset) => { if (t.Success) tcs.TrySetResult(asset); else tcs.TrySetResult(null); }
            };
            Client.Assets.RequestEstateAsset(transfer, EstateAssetType.Covenant);
            return tcs.Task;
        }

        /// <summary>
        /// Upload a terrain RAW file
        /// </summary>
        /// <param name="fileData">A byte array containing the encoded terrain data</param>
        /// <param name="fileName">The name of the file being uploaded</param>
        /// <returns>The id of the transfer request</returns>
        public UUID UploadTerrain(byte[] fileData, string fileName)
        {
            var upload = new AssetUpload
            {
                AssetData = fileData,
                AssetType = AssetType.Unknown,
                Size = fileData.Length,
                ID = UUID.Random()
            };

            // Tell the library we have a pending file to upload
            Client.Assets.SetPendingAssetUploadData(upload);

            // Create and populate a list with commands specific to uploading a raw terrain file
            var paramList = new List<string>
            {
                "upload filename",
                fileName
            };

            // Tell the simulator we have a new raw file to upload
            Client.Estate.EstateOwnerMessage("terrain", paramList);

            return upload.ID;
        }

        /// <summary>
        /// Teleports all users home in current Estate
        /// </summary>
        public void TeleportHomeAllUsers()
        {
            var Params = new List<string> { Client.Self.AgentID.ToString() };
            EstateOwnerMessage("teleporthomeallusers", Params);
        }

        /// <summary>
        /// Remove estate manager</summary>
        /// <param name="userID">Key of Agent to Remove</param>
        /// <param name="allEstates">removes manager to this estate and all others owned by the estate owner</param>
        public void RemoveEstateManager(UUID userID, bool allEstates)
        {
            var flag = allEstates ? (uint)EstateAccessDelta.RemoveManagerAllEstates : (uint)EstateAccessDelta.RemoveManager;
            var listParams = new List<string>
            {
                Client.Self.AgentID.ToString(),
                flag.ToString(),
                userID.ToString()
            };
            EstateOwnerMessage("estateaccessdelta", listParams);
        }

        /// <summary>
        /// Add estate manager</summary>
        /// <param name="userID">Key of Agent to Add</param>
        /// <param name="allEstates">Add agent as manager to this estate and all others owned by the estate owner</param>
        public void AddEstateManager(UUID userID, bool allEstates)
        {
            var flag = allEstates ? (uint)EstateAccessDelta.AddManagerAllEstates : (uint)EstateAccessDelta.AddManager;
            var listParams = new List<string>
            {
                Client.Self.AgentID.ToString(),
                flag.ToString(),
                userID.ToString()
            };
            EstateOwnerMessage("estateaccessdelta", listParams);
        }

        /// <summary>
        /// Add's an agent to the estate Allowed list</summary>
        /// <param name="userID">Key of Agent to Add</param>
        /// <param name="allEstates">Add agent as an allowed resident to All estates if true</param>
        public void AddAllowedUser(UUID userID, bool allEstates)
        {
            var flag = allEstates ? (uint)EstateAccessDelta.AddAllowedAllEstates : (uint)EstateAccessDelta.AddUserAsAllowed;
            var listParams = new List<string>
            {
                Client.Self.AgentID.ToString(),
                flag.ToString(),
                userID.ToString()
            };
            EstateOwnerMessage("estateaccessdelta", listParams);
        }

        /// <summary>
        /// Removes an agent from the estate Allowed list</summary>
        /// <param name="userID">Key of Agent to Remove</param>
        /// <param name="allEstates">Removes agent as an allowed resident from All estates if true</param>
        public void RemoveAllowedUser(UUID userID, bool allEstates)
        {
            var flag = allEstates ? (uint)EstateAccessDelta.RemoveUserAllowedAllEstates : (uint)EstateAccessDelta.RemoveUserAsAllowed;
            var listParams = new List<string>
            {
                Client.Self.AgentID.ToString(),
                flag.ToString(),
                userID.ToString()
            };
            EstateOwnerMessage("estateaccessdelta", listParams);
        }
        ///
        /// <summary>
        /// Adds a group to the estate Allowed list</summary>
        /// <param name="groupID">Key of Group to Add</param>
        /// <param name="allEstates">Add Group as an allowed group to All estates if true</param>
        public void AddAllowedGroup(UUID groupID, bool allEstates)
        {
            var flag = allEstates ? (uint)EstateAccessDelta.AddGroupAllowedAllEstates : (uint)EstateAccessDelta.AddGroupAsAllowed;
            var listParams = new List<string>
            {
                Client.Self.AgentID.ToString(),
                flag.ToString(),
                groupID.ToString()
            };
            EstateOwnerMessage("estateaccessdelta", listParams);
        }
        ///
        /// <summary>
        /// Removes a group from the estate Allowed list</summary>
        /// <param name="groupID">Key of Group to Remove</param>
        /// <param name="allEstates">Removes Group as an allowed Group from All estates if true</param>
        public void RemoveAllowedGroup(UUID groupID, bool allEstates)
        {
            var listParams = new List<string>();
            var flag = allEstates ? (uint)EstateAccessDelta.RemoveGroupAllowedAllEstates : (uint)EstateAccessDelta.RemoveGroupAsAllowed;
            listParams.Add(Client.Self.AgentID.ToString());
            listParams.Add(flag.ToString());
            listParams.Add(groupID.ToString());
            EstateOwnerMessage("estateaccessdelta", listParams);
        }

        #region EstateInfo
        /// <summary>
        /// Commit EstateChangeInfo for a given estate
        /// </summary>
        /// <param name="estateName">Name of estate to change</param>
        /// <param name="sunHour">Sun hour</param>
        /// <param name="flags"><see cref="RegionFlags"/> to commit</param>
        /// <param name="cancellationToken">Cancellation token for the request</param>
        public async Task SendEstateChangeInfoAsync(string estateName, float sunHour, RegionFlags flags, CancellationToken cancellationToken = default)
        {
            var cap = Client.Network.CurrentSim?.Caps?.CapabilityURI("EstateChangeInfo");
            if (cap != null)
            {
                if (await SendEstateChangeInfoHttp(cap, estateName, sunHour, flags, cancellationToken))
                {
                    return;
                }
            }
            SendEstateChangeInfoDataserver(estateName, sunHour, flags);
        }

        /// <summary>
        /// Commit EstateChangeInfo for a given estate via HTTP cap.
        /// </summary>
        /// <param name="uri"></param>
        /// <param name="estateName"></param>
        /// <param name="sunHour"></param>
        /// <param name="flags"></param>
        /// <param name="cancellationToken"></param>
        /// <returns>Success of request</returns>
        /// <seealso cref="SendEstateChangeInfoAsync"/>
        /// <remarks>Prefer <see cref="SendEstateChangeInfoAsync"/> which handles HTTP with LLUDP fallback</remarks>
        private async Task<bool> SendEstateChangeInfoHttp(Uri uri, string estateName, float sunHour, RegionFlags flags, CancellationToken cancellationToken = default)
        {
            var payload = new OSDMap
            {
                ["estate_name"] = estateName,
                ["is_sun_fixed"] = flags.HasFlag(RegionFlags.SunFixed),
                ["is_externally_visible"] = flags.HasFlag(RegionFlags.ExternallyVisible),
                ["allow_direct_teleport"] = flags.HasFlag(RegionFlags.AllowDirectTeleport),
                ["deny_anonymous"] = flags.HasFlag(RegionFlags.DenyAnonymous),
                ["deny_age_unverified"] = flags.HasFlag(RegionFlags.DenyAgeUnverified), 
                ["block_bots"] = flags.HasFlag(RegionFlags.DenyBots),
                ["allow_voice_chat"] = flags.HasFlag(RegionFlags.AllowVoice),
                ["override_public_access"] = flags.HasFlag(RegionFlags.AllowAccessOverride),
                ["invoice"] = UUID.Random()
            };
            using (var content = new StringContent(OSDParser.SerializeLLSDXmlString(payload), Encoding.UTF8, HttpCapsClient.LLSD_XML)) 
            {
                using (var reply = await Client.HttpCapsClient.PostAsync(uri, content, cancellationToken))
                {
                    if (reply != null && reply.IsSuccessStatusCode)
                    {
                        Logger.Info($"Committed estate change info for {estateName}", Client);
                        return true;
                    }
                    Logger.Warn($"Failed to commit estate info for {estateName}", Client);
                    return false;
                }
            }
        }

        /// <summary>
        /// Commit EstateChangeInfo for a given estate via LLUDP
        /// </summary>
        /// <param name="estateName"></param>
        /// <param name="sunHour"></param>
        /// <param name="flags"></param>
        /// <seealso cref="SendEstateChangeInfoAsync"/>
        /// <remarks>This is the deprecated way of doing things and is best NOT to use outright.
        /// Prefer <see cref="SendEstateChangeInfoAsync"/></remarks>
        public void SendEstateChangeInfoDataserver(string estateName, float sunHour, RegionFlags flags)
        {
            var payload = new List<string>
            {
                estateName,
                ((uint)flags).ToString(CultureInfo.InvariantCulture),
                ((int)(sunHour * 1024.0f)).ToString(CultureInfo.InvariantCulture)
            };
            EstateOwnerMessage("estatechangeinfo", payload);
        }

        #endregion EstateInfo

        #endregion Public Methods

        #region Packet Handlers

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void EstateCovenantReplyHandler(object? sender, PacketReceivedEventArgs e)
        {
            var reply = (EstateCovenantReplyPacket)e.Packet;
            OnEstateCovenantReply(new EstateCovenantReplyEventArgs(
               reply.Data.CovenantID,
               reply.Data.CovenantTimestamp,
               Utils.BytesToString(reply.Data.EstateName),
               reply.Data.EstateOwnerID));
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void EstateOwnerMessageHandler(object? sender, PacketReceivedEventArgs e)
        {
            var message = (EstateOwnerMessagePacket)e.Packet;
            var method = Utils.BytesToString(message.MethodData.Method);

            if (method == "estateupdateinfo")
            {
                var estateName = Utils.BytesToString(message.ParamList[0].Parameter);
                var estateOwner = new UUID(Utils.BytesToString(message.ParamList[1].Parameter));
                var estateID = Utils.BytesToUInt(message.ParamList[2].Parameter);
                var flags = (RegionFlags)Utils.BytesToUInt64(message.ParamList[3].Parameter);
                var sunHour = Utils.BytesToInt(message.ParamList[4].Parameter);
                
                //var parentEstateID = Utils.BytesToUInt(message.ParamList[5].Parameter);
                //var covenantID = new UUID(Utils.BytesToString(message.ParamList[6].Parameter));
                //var covenantTimestamp = Utils.BytesToString(message.ParamList[7].Parameter);
                //var sendToAgentOnly = Utils.BytesToString(message.ParamList[8].Parameter);
                //var abuseEmail = Utils.BytesToString(message.ParamList[9].Parameter);

                OnEstateUpdateInfoReply(new EstateUpdateInfoReplyEventArgs(estateName, estateOwner, estateID, flags, sunHour));
            }
            else if (method == "setaccess")
            {
                uint estateID = Utils.BytesToUInt(message.ParamList[0].Parameter);
                if (message.ParamList.Length > 1)
                {
                    //param comes in as a string for some reason
                    uint param;
                    if (!uint.TryParse(Utils.BytesToString(message.ParamList[1].Parameter), out param)) { return; }

                    var accessType = (EstateAccessReplyDelta)param;

                    int count;
                    switch (accessType)
                    {
                        case EstateAccessReplyDelta.EstateManagers:
                            //if (OnGetEstateManagers != null)
                            {
                                if (message.ParamList.Length > 5)
                                {
                                    if (!int.TryParse(Utils.BytesToString(message.ParamList[5].Parameter), out count)) { return; }
                                    var managers = new List<UUID>();
                                    for (var i = 6; i < message.ParamList.Length; i++)
                                    {
                                        try
                                        {
                                            var managerID = new UUID(message.ParamList[i].Parameter, 0);
                                            managers.Add(managerID);
                                        }
                                        catch (Exception ex) { Logger.Error(ex.Message, ex, Client); }
                                    }
                                    OnEstateManagersReply(new EstateManagersReplyEventArgs(estateID, count, managers));
                                }
                            }
                            break;

                        case EstateAccessReplyDelta.EstateBans:
                            //if (OnGetEstateBans != null)
                            {
                                if (message.ParamList.Length > 5)
                                {
                                    if (!int.TryParse(Utils.BytesToString(message.ParamList[4].Parameter), out count)) { return; }
                                    var bannedUsers = new List<UUID>();
                                    for (var i = 6; i < message.ParamList.Length; i++)
                                    {
                                        try
                                        {
                                            var bannedID = new UUID(message.ParamList[i].Parameter, 0);
                                            bannedUsers.Add(bannedID);
                                        }
                                        catch (Exception ex) { Logger.Error(ex.Message, ex, Client); }
                                    }
                                    OnEstateBansReply(new EstateBansReplyEventArgs(estateID, count, bannedUsers));
                                }
                            }
                            break;

                        case EstateAccessReplyDelta.AllowedUsers:
                            //if (OnGetAllowedUsers != null)
                            {
                                if (message.ParamList.Length > 5)
                                {
                                    if (!int.TryParse(Utils.BytesToString(message.ParamList[2].Parameter), out count)) { return; }
                                    var allowedUsers = new List<UUID>();
                                    for (var i = 6; i < message.ParamList.Length; i++)
                                    {
                                        try
                                        {
                                            var allowedID = new UUID(message.ParamList[i].Parameter, 0);
                                            allowedUsers.Add(allowedID);
                                        }
                                        catch (Exception ex) { Logger.Error(ex.Message, ex, Client); }
                                    }
                                    OnEstateUsersReply(new EstateUsersReplyEventArgs(estateID, count, allowedUsers));
                                }
                            }
                            break;

                        case EstateAccessReplyDelta.AllowedGroups:
                            //if (OnGetAllowedGroups != null)
                            {
                                if (message.ParamList.Length > 5)
                                {
                                    if (!int.TryParse(Utils.BytesToString(message.ParamList[3].Parameter), out count)) { return; }
                                    var allowedGroups = new List<UUID>();
                                    for (var i = 6; i < message.ParamList.Length; i++)
                                    {
                                        try
                                        {
                                            var groupID = new UUID(message.ParamList[i].Parameter, 0);
                                            allowedGroups.Add(groupID);
                                        }
                                        catch (Exception ex) { Logger.Error(ex.Message, ex, Client); }
                                    }
                                    OnEstateGroupsReply(new EstateGroupsReplyEventArgs(estateID, count, allowedGroups));
                                }
                            }
                            break;
                    }
                }
            } 
            else if (method == "setexperience")
            {
                // key = "setexperience"
                // ParamList[0] = str(estate_id)            (unused here)
                // ParamList[1] = str(send_to_agent_only)    (unused here)
                // ParamList[2] = str(num blocked)
                // ParamList[3] = str(num trusted)
                // ParamList[4] = str(num allowed)
                // ParamList[5..] = bin(uuid) x num blocked, then x num trusted, then x num allowed
                if (message.ParamList.Length >= 5
                    && int.TryParse(Utils.BytesToString(message.ParamList[2].Parameter), out var numBlocked)
                    && int.TryParse(Utils.BytesToString(message.ParamList[3].Parameter), out var numTrusted)
                    && int.TryParse(Utils.BytesToString(message.ParamList[4].Parameter), out var numAllowed))
                {
                    var index = 5;
                    var blocked = ReadEstateExperienceIds(message, ref index, numBlocked);
                    var trusted = ReadEstateExperienceIds(message, ref index, numTrusted);
                    var allowed = ReadEstateExperienceIds(message, ref index, numAllowed);

                    OnEstateExperienceReply(new EstateExperienceReplyEventArgs(blocked, trusted, allowed));
                }
            }
        }

        /// <summary>Reads <paramref name="count"/> binary-packed UUIDs from an EstateOwnerMessage's
        /// ParamList starting at <paramref name="index"/>, advancing it past the entries consumed.</summary>
        private List<UUID> ReadEstateExperienceIds(EstateOwnerMessagePacket message, ref int index, int count)
        {
            var ids = new List<UUID>(Math.Max(0, count));
            for (var n = 0; n < count && index < message.ParamList.Length; n++, index++)
            {
                try
                {
                    ids.Add(new UUID(message.ParamList[index].Parameter, 0));
                }
                catch (Exception ex) { Logger.Error(ex.Message, ex, Client); }
            }
            return ids;
        }

        /// <summary>Process an incoming packet and raise the appropriate events</summary>
        /// <param name="sender">The sender</param>
        /// <param name="e">The EventArgs object containing the packet data</param>
        protected void LandStatReplyHandler(object? sender, PacketReceivedEventArgs e)
        {
            var p = (LandStatReplyPacket)e.Packet;
            var Tasks = new Dictionary<UUID, EstateTask>();

            foreach (var rep in p.ReportData)
            {
                var task = new EstateTask
                {
                    Position = new Vector3(rep.LocationX, rep.LocationY, rep.LocationZ),
                    Score = rep.Score,
                    TaskID = rep.TaskID,
                    TaskLocalID = rep.TaskLocalID,
                    TaskName = Utils.BytesToString(rep.TaskName),
                    OwnerName = Utils.BytesToString(rep.OwnerName)
                };
                Tasks.Add(task.TaskID, task);
            }

            var type = (LandStatReportType)p.RequestData.ReportType;

            if (type == LandStatReportType.TopScripts)
            {
                OnTopScriptsReply(new TopScriptsReplyEventArgs((int)p.RequestData.TotalObjectCount, Tasks));
            }
            else if (type == LandStatReportType.TopColliders)
            {
                OnTopCollidersReply(new TopCollidersReplyEventArgs((int)p.RequestData.TotalObjectCount, Tasks));
            }
        }
        private void LandStatCapsReplyHandler(string capsKey, IMessage message, Simulator simulator)
        {
            var m = (LandStatReplyMessage)message;
            var Tasks = new Dictionary<UUID, EstateTask>();

            foreach (var rep in m.ReportDataBlocks)
            {
                var task = new EstateTask
                {
                    Position = rep.Location,
                    Score = rep.Score,
                    MonoScore = rep.MonoScore,
                    TaskID = rep.TaskID,
                    TaskLocalID = rep.TaskLocalID,
                    TaskName = rep.TaskName,
                    OwnerName = rep.OwnerName
                };
                Tasks.Add(task.TaskID, task);
            }

            var type = (LandStatReportType)m.ReportType;

            if (type == LandStatReportType.TopScripts)
            {
                OnTopScriptsReply(new TopScriptsReplyEventArgs((int)m.TotalObjectCount, Tasks));
            }
            else if (type == LandStatReportType.TopColliders)
            {
                OnTopCollidersReply(new TopCollidersReplyEventArgs((int)m.TotalObjectCount, Tasks));
            }
        }
        #endregion

        #region SimConsoleAsync

        // Only one console command can be outstanding at a time: the SimConsoleAsync capability's
        // POST response carries no output, and the real reply arrives later via the untargeted
        // SimConsoleResponse event, with no request/response correlation ID (matching the reference
        // viewer's own single-floater, single-outstanding-command model in llfloaterregiondebugconsole.cpp).
        private readonly SemaphoreSlim m_SimConsoleLock = new SemaphoreSlim(1, 1);
        private TaskCompletionSource<string>? m_PendingSimConsoleResponse;

        /// <summary>
        /// Sends a console command to the simulator via the SimConsoleAsync capability and
        /// returns the simulator's text output.
        /// Requires estate owner/manager privileges or god mode.
        /// Corresponds to LLFloaterRegionDebugConsole::onInput in the SL C++ viewer
        /// (llfloaterregiondebugconsole.cpp). The POST response itself carries no output for this
        /// capability; the simulator's reply arrives separately via the SimConsoleResponse event.
        /// </summary>
        /// <param name="command">The console command to execute</param>
        /// <param name="responseTimeout">How long to wait for the SimConsoleResponse event before giving up</param>
        /// <param name="cancellationToken"></param>
        /// <returns>The simulator's text response, or null if the capability is unavailable, the
        /// request fails, or no response arrives before <paramref name="responseTimeout"/> elapses</returns>
        public async Task<string?> SendSimConsoleCommandAsync(string command, TimeSpan responseTimeout = default,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Uri? cap = Client.Network.CurrentSim?.Caps?.CapabilityURI("SimConsoleAsync");
            if (cap == null)
            {
                Logger.Warn("SimConsoleAsync capability not available.", Client);
                return null;
            }

            if (responseTimeout == default) { responseTimeout = TimeSpan.FromSeconds(10); }

            var msg = new SimConsoleAsyncMessage { Command = command };

            await m_SimConsoleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                m_PendingSimConsoleResponse = tcs;

                try
                {
                    var (response, _) = await Client.HttpCapsClient.PostAsync(cap, OSDFormat.Xml, msg.Serialize(), cancellationToken).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        Logger.Warn($"SimConsoleAsync POST non-success status: {response.StatusCode}", Client);
                        return null;
                    }
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    Logger.Warn($"SimConsoleAsync failed: {ex.Message}", Client);
                    return null;
                }

                using var timeoutCts = new CancellationTokenSource(responseTimeout);
                using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
                var delayTask = Task.Delay(Timeout.InfiniteTimeSpan, linkedCts.Token);

                var completed = await Task.WhenAny(tcs.Task, delayTask).ConfigureAwait(false);
                if (completed == tcs.Task)
                {
                    return await tcs.Task.ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
                Logger.Warn("SimConsoleAsync timed out waiting for SimConsoleResponse.", Client);
                return null;
            }
            finally
            {
                m_PendingSimConsoleResponse = null;
                m_SimConsoleLock.Release();
            }
        }

        /// <summary>Handles the SimConsoleResponse event queue message, completing whichever
        /// <see cref="SendSimConsoleCommandAsync"/> call is currently awaiting a response.</summary>
        private void SimConsoleResponseHandler(string capsKey, IMessage message, Simulator simulator)
        {
            if (!(message is SimConsoleResponseMessage msg)) { return; }
            m_PendingSimConsoleResponse?.TrySetResult(msg.Body);
        }

        #endregion

        #region RegionSchedule

        /// <summary>Matches the reference viewer's CHECKBOX_PREFIXES order exactly
        /// (llfloaterregionrestartschedule.cpp): s,m,t,w,r,f,a = Sun..Sat. Note "r" for Thursday and
        /// "a" for Saturday disambiguate from Tuesday ("t") and Sunday ("s").</summary>
        private static readonly (char Letter, RegionRestartDays Day)[] DayLetters =
        {
            ('s', RegionRestartDays.Sunday),
            ('m', RegionRestartDays.Monday),
            ('t', RegionRestartDays.Tuesday),
            ('w', RegionRestartDays.Wednesday),
            ('r', RegionRestartDays.Thursday),
            ('f', RegionRestartDays.Friday),
            ('a', RegionRestartDays.Saturday)
        };

        private static string DaysToLetters(RegionRestartDays days)
        {
            var sb = new StringBuilder();
            foreach (var (letter, day) in DayLetters)
            {
                if (days.HasFlag(day)) { sb.Append(char.ToUpperInvariant(letter)); }
            }
            return sb.ToString();
        }

        private static RegionRestartDays LettersToDays(string letters)
        {
            var days = RegionRestartDays.None;
            if (string.IsNullOrEmpty(letters)) { return days; }
            foreach (var c in letters.ToLowerInvariant())
            {
                foreach (var (letter, day) in DayLetters)
                {
                    if (letter == c) { days |= day; break; }
                }
            }
            return days;
        }

        /// <summary>
        /// Retrieves the region's automatic restart schedule via the RegionSchedule capability.
        /// Corresponds to LLFloaterRegionRestartSchedule::requestRegionShcheduleCoro in the SL C++
        /// viewer (llfloaterregionrestartschedule.cpp). Requires estate owner/manager privileges.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>The region's restart schedule, or null if no schedule is configured, the
        /// capability is unavailable, or the request fails</returns>
        public async Task<RegionRestartSchedule?> GetRegionRestartScheduleAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Uri? cap = Client.Network.CurrentSim?.Caps?.CapabilityURI("RegionSchedule");
            if (cap == null)
            {
                Logger.Warn("RegionSchedule capability not available.", Client);
                return null;
            }

            try
            {
                var (response, data) = await Client.HttpCapsClient.GetAsync(cap, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    Logger.Warn($"RegionSchedule GET non-success status: {response.StatusCode}", Client);
                    return null;
                }
                if (data == null) { return null; }

                if (!(OSDParser.Deserialize(data) is OSDMap map) || !(map["restart"] is OSDMap restart))
                {
                    return null; // no restart schedule currently configured
                }

                bool isDaily = restart["type"].AsString() != "W";
                return new RegionRestartSchedule
                {
                    IsDaily = isDaily,
                    Days = isDaily ? RegionRestartDays.All : LettersToDays(restart["days"].AsString()),
                    Time = TimeSpan.FromSeconds(restart["time"].AsInteger())
                };
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                Logger.Error("Failed fetching RegionSchedule", ex, Client);
                return null;
            }
        }

        /// <summary>
        /// Sets or clears the region's automatic restart schedule via the RegionSchedule capability.
        /// Corresponds to LLFloaterRegionRestartSchedule::onSaveButtonClicked in the SL C++ viewer
        /// (llfloaterregionrestartschedule.cpp). Pass a non-daily schedule with
        /// <see cref="RegionRestartSchedule.Days"/> set to <see cref="RegionRestartDays.None"/> to
        /// clear/disable the schedule (matches the reference viewer's "if days are empty, will
        /// reset schedule" behavior). Requires estate owner/manager privileges.
        /// </summary>
        /// <param name="schedule">The schedule to apply</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>True if the server accepted the change</returns>
        public async Task<bool> SetRegionRestartScheduleAsync(RegionRestartSchedule schedule, CancellationToken cancellationToken = default)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));
            cancellationToken.ThrowIfCancellationRequested();

            Uri? cap = Client.Network.CurrentSim?.Caps?.CapabilityURI("RegionSchedule");
            if (cap == null)
            {
                Logger.Warn("RegionSchedule capability not available.", Client);
                return false;
            }

            var restart = new OSDMap();
            if (schedule.IsDaily)
            {
                restart["type"] = OSD.FromString("D");
            }
            else
            {
                restart["type"] = OSD.FromString("W");
                restart["days"] = OSD.FromString(DaysToLetters(schedule.Days));
            }
            restart["time"] = OSD.FromInteger((int)schedule.Time.TotalSeconds);

            var body = new OSDMap { ["restart"] = restart };

            try
            {
                var (response, _) = await Client.HttpCapsClient.PostAsync(cap, OSDFormat.Xml, body, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    Logger.Warn($"RegionSchedule POST non-success status: {response.StatusCode}", Client);
                }
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                Logger.Error("Failed setting RegionSchedule", ex, Client);
                return false;
            }
        }

        #endregion

        #region Voice Moderation

        /// <summary>
        /// Mutes or unmutes one resident's nearby (spatially-proximate) voice chat, via the
        /// SpatialVoiceModerationRequest capability. Mirrors
        /// LLNearbyVoiceModeration::requestMuteIndividual (llnearbyvoicemoderation.cpp):
        /// POST {"operand":"mute"|"unmute","agent_id":&lt;uuid&gt;}. The simulator itself gates
        /// who may call this to estate managers and parcel owners/moderators -- this library does
        /// not duplicate that check client-side.
        /// </summary>
        /// <param name="agentID">UUID of the resident to mute or unmute</param>
        /// <param name="mute">True to mute, false to unmute</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>True if the simulator accepted the request</returns>
        public async Task<bool> SetNearbyVoiceMutedAsync(UUID agentID, bool mute, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Uri? cap = Client.Network.CurrentSim?.Caps?.CapabilityURI("SpatialVoiceModerationRequest");
            if (cap == null)
            {
                Logger.Warn("SpatialVoiceModerationRequest capability not available.", Client);
                return false;
            }

            var body = new OSDMap
            {
                ["operand"] = OSD.FromString(mute ? "mute" : "unmute"),
                ["agent_id"] = OSD.FromUUID(agentID)
            };

            try
            {
                var (response, _) = await Client.HttpCapsClient.PostAsync(cap, OSDFormat.Xml, body, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    Logger.Warn($"SpatialVoiceModerationRequest POST non-success status: {response.StatusCode}", Client);
                }
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                Logger.Error($"Failed setting nearby voice mute for {agentID}", ex, Client);
                return false;
            }
        }

        /// <summary>
        /// Mutes or unmutes nearby (spatially-proximate) voice chat for every resident in the
        /// current region, via the SpatialVoiceModerationRequest capability. Mirrors
        /// LLNearbyVoiceModeration::requestMuteAll: POST {"operand":"mute_all"|"unmute_all"}.
        /// </summary>
        /// <param name="mute">True to mute everyone, false to unmute everyone</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>True if the simulator accepted the request</returns>
        public async Task<bool> SetNearbyVoiceMutedForAllAsync(bool mute, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Uri? cap = Client.Network.CurrentSim?.Caps?.CapabilityURI("SpatialVoiceModerationRequest");
            if (cap == null)
            {
                Logger.Warn("SpatialVoiceModerationRequest capability not available.", Client);
                return false;
            }

            var body = new OSDMap
            {
                ["operand"] = OSD.FromString(mute ? "mute_all" : "unmute_all")
            };

            try
            {
                var (response, _) = await Client.HttpCapsClient.PostAsync(cap, OSDFormat.Xml, body, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    Logger.Warn($"SpatialVoiceModerationRequest POST non-success status: {response.StatusCode}", Client);
                }
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                Logger.Error("Failed setting nearby voice mute for all residents", ex, Client);
                return false;
            }
        }

        #endregion

        #region IDisposable

        /// <summary>
        /// Dispose pattern. Unregister network callbacks and event callbacks.
        /// </summary>
        /// <param name="disposing"></param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposed) return;

            if (disposing)
            {
                try
                {
                    if (Client?.Network != null)
                    {
                        try { Client.Network.UnregisterCallback(PacketType.LandStatReply, LandStatReplyHandler); } catch { }
                        try { Client.Network.UnregisterCallback(PacketType.EstateOwnerMessage, EstateOwnerMessageHandler); } catch { }
                        try { Client.Network.UnregisterCallback(PacketType.EstateCovenantReply, EstateCovenantReplyHandler); } catch { }
                        try { if (m_LandStatCapsCallback != null) Client.Network.UnregisterEventCallback("LandStatReply", m_LandStatCapsCallback); } catch { }
                        try { if (m_SimConsoleResponseCallback != null) Client.Network.UnregisterEventCallback("SimConsoleResponse", m_SimConsoleResponseCallback); } catch { }
                    }
                    try { m_SimConsoleLock.Dispose(); } catch { }
                }
                catch (Exception ex)
                {
                    Logger.Error("Exception while disposing EstateTools: " + ex.Message, ex, Client);
                }
            }

            disposed = true;
        }

        /// <summary>
        /// Public Dispose
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Finalizer
        /// </summary>
        ~EstateTools()
        {
            Dispose(false);
        }

        #endregion
    }
    #region EstateTools EventArgs Classes

    /// <summary>Raised on LandStatReply when the report type is for "top colliders"</summary>
    public class TopCollidersReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The number of returned items in LandStatReply
        /// </summary>
        public int ObjectCount { get; }

        /// <summary>
        /// A Dictionary of Object UUIDs to tasks returned in LandStatReply
        /// </summary>
        public Dictionary<UUID, EstateTask> Tasks { get; }

        /// <summary>Construct a new instance of the TopCollidersReplyEventArgs class</summary>
        /// <param name="objectCount">The number of returned items in LandStatReply</param>
        /// <param name="tasks">Dictionary of Object UUIDs to tasks returned in LandStatReply</param>
        public TopCollidersReplyEventArgs(int objectCount, Dictionary<UUID, EstateTask> tasks)
        {
            this.ObjectCount = objectCount;
            this.Tasks = tasks;
        }
    }

    /// <summary>Raised on LandStatReply when the report type is for "top Scripts"</summary>
    public class TopScriptsReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The number of scripts returned in LandStatReply
        /// </summary>
        public int ObjectCount { get; }

        /// <summary>
        /// A Dictionary of Object UUIDs to tasks returned in LandStatReply
        /// </summary>
        public Dictionary<UUID, EstateTask> Tasks { get; }

        /// <summary>Construct a new instance of the TopScriptsReplyEventArgs class</summary>
        /// <param name="objectCount">The number of returned items in LandStatReply</param>
        /// <param name="tasks">Dictionary of Object UUIDs to tasks returned in LandStatReply</param>
        public TopScriptsReplyEventArgs(int objectCount, Dictionary<UUID, EstateTask> tasks)
        {
            this.ObjectCount = objectCount;
            this.Tasks = tasks;
        }
    }

    /// <summary>Returned, along with other info, upon a successful .RequestInfo()</summary>
    public class EstateBansReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The identifier of the estate
        /// </summary>
        public uint EstateID { get; }

        /// <summary>
        /// The number of returned items
        /// </summary>
        public int Count { get; }

        /// <summary>
        /// List of UUIDs of Banned Users
        /// </summary>
        public List<UUID> Banned { get; }

        /// <summary>Construct a new instance of the EstateBansReplyEventArgs class</summary>
        /// <param name="estateID">The estate's identifier on the grid</param>
        /// <param name="count">The number of returned items in LandStatReply</param>
        /// <param name="banned">User UUIDs banned</param>
        public EstateBansReplyEventArgs(uint estateID, int count, List<UUID> banned)
        {
            this.EstateID = estateID;
            this.Count = count;
            this.Banned = banned;
        }
    }

    /// <summary>Returned, along with other info, upon a successful .RequestInfo()</summary>
    public class EstateUsersReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The identifier of the estate
        /// </summary>
        public uint EstateID { get; }

        /// <summary>
        /// The number of returned items
        /// </summary>
        public int Count { get; }

        /// <summary>
        /// List of UUIDs of Allowed Users
        /// </summary>
        public List<UUID> AllowedUsers { get; }

        /// <summary>Construct a new instance of the EstateUsersReplyEventArgs class</summary>
        /// <param name="estateID">The estate's identifier on the grid</param>
        /// <param name="count">The number of users</param>
        /// <param name="allowedUsers">Allowed users UUIDs</param>
        public EstateUsersReplyEventArgs(uint estateID, int count, List<UUID> allowedUsers)
        {
            this.EstateID = estateID;
            this.Count = count;
            this.AllowedUsers = allowedUsers;
        }
    }

    /// <summary>Returned, along with other info, upon a successful .RequestInfo()</summary>
    public class EstateGroupsReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The identifier of the estate
        /// </summary>
        public uint EstateID { get; }

        /// <summary>
        /// The number of returned items
        /// </summary>
        public int Count { get; }

        /// <summary>
        /// List of UUIDs of Allowed Groups
        /// </summary>
        public List<UUID> AllowedGroups { get; }

        /// <summary>Construct a new instance of the EstateGroupsReplyEventArgs class</summary>
        /// <param name="estateID">The estate's identifier on the grid</param>
        /// <param name="count">The number of Groups</param>
        /// <param name="allowedGroups">Allowed Groups UUIDs</param>
        public EstateGroupsReplyEventArgs(uint estateID, int count, List<UUID> allowedGroups)
        {
            this.EstateID = estateID;
            this.Count = count;
            this.AllowedGroups = allowedGroups;
        }
    }

    /// <summary>Returned, along with other info, upon a successful .RequestInfo()</summary>
    public class EstateManagersReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The identifier of the estate
        /// </summary>
        public uint EstateID { get; }

        /// <summary>
        /// The number of returned items
        /// </summary>
        public int Count { get; }

        /// <summary>
        /// List of UUIDs of the Estate's Managers
        /// </summary>
        public List<UUID> Managers { get; }

        /// <summary>Construct a new instance of the EstateManagersReplyEventArgs class</summary>
        /// <param name="estateID">The estate's identifier on the grid</param>
        /// <param name="count">The number of Managers</param>
        /// <param name="managers"> Managers UUIDs</param>
        public EstateManagersReplyEventArgs(uint estateID, int count, List<UUID> managers)
        {
            this.EstateID = estateID;
            this.Count = count;
            this.Managers = managers;
        }
    }

    /// <summary>Returned when the data server sends the estate's key/trusted/allowed/blocked
    /// experience lists (Region/Estate &gt; Experiences tab)</summary>
    public class EstateExperienceReplyEventArgs : EventArgs
    {
        /// <summary>Experiences blocked estate-wide</summary>
        public List<UUID> Blocked { get; }

        /// <summary>Experiences trusted (key) by the estate</summary>
        public List<UUID> Trusted { get; }

        /// <summary>Experiences explicitly allowed on the estate</summary>
        public List<UUID> Allowed { get; }

        /// <summary>Construct a new instance of the EstateExperienceReplyEventArgs class</summary>
        /// <param name="blocked">Blocked experience UUIDs</param>
        /// <param name="trusted">Trusted (key) experience UUIDs</param>
        /// <param name="allowed">Allowed experience UUIDs</param>
        public EstateExperienceReplyEventArgs(List<UUID> blocked, List<UUID> trusted, List<UUID> allowed)
        {
            this.Blocked = blocked;
            this.Trusted = trusted;
            this.Allowed = allowed;
        }
    }

    /// <summary>Returned, along with other info, upon a successful .RequestInfo()</summary>
    public class EstateCovenantReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The Covenant
        /// </summary>
        public UUID CovenantID { get; }

        /// <summary>
        /// The timestamp
        /// </summary>
        public long Timestamp { get; }

        /// <summary>
        /// The Estate name
        /// </summary>
        public string EstateName { get; }

        /// <summary>
        /// The Estate Owner's ID (can be a GroupID)
        /// </summary>
        public UUID EstateOwnerID { get; }

        /// <summary>Construct a new instance of the EstateCovenantReplyEventArgs class</summary>
        /// <param name="covenantID">The Covenant ID</param>
        /// <param name="timestamp">The timestamp</param>
        /// <param name="estateName">The estate's name</param>
        /// <param name="estateOwnerID">The Estate Owner's ID (can be a GroupID)</param>
        public EstateCovenantReplyEventArgs(UUID covenantID, long timestamp, string estateName, UUID estateOwnerID)
        {
            this.CovenantID = covenantID;
            this.Timestamp = timestamp;
            this.EstateName = estateName;
            this.EstateOwnerID = estateOwnerID;
        }
    }

    /// <summary>Returned, along with other info, upon a successful .RequestInfo()</summary>
    public class EstateUpdateInfoReplyEventArgs : EventArgs
    {
        /// <summary>
        /// The estate's name
        /// </summary>
        public string EstateName { get; }

        /// <summary>
        /// The Estate Owner's ID (can be a GroupID)
        /// </summary>
        public UUID EstateOwner { get; }

        /// <summary>
        /// The identifier of the estate on the grid
        /// </summary>
        public uint EstateID { get; }

        /// <summary><see cref="RegionFlags"/> for estate</summary>
        public RegionFlags Flags { get; }

        /// <summary>Sun hour in estate</summary>
        public int SunHour { get; }

        /// <summary>Construct a new instance of the EstateUpdateInfoReplyEventArgs class</summary>
        /// <param name="estateName">The estate's name</param>
        /// <param name="estateOwner">The Estate Owners ID (can be a GroupID)</param>
        /// <param name="estateID">The estate's identifier on the grid</param>
        /// <param name="flags">The state <see cref="RegionFlags"/></param>
        /// <param name="sunHour">Sun hour on the estate</param>
        public EstateUpdateInfoReplyEventArgs(string estateName, UUID estateOwner, uint estateID, RegionFlags flags, int sunHour)
        {
            this.EstateName = estateName;
            this.EstateOwner = estateOwner;
            this.EstateID = estateID;
            this.Flags = flags;
            this.SunHour = sunHour;
        }
    }
    #endregion
}

