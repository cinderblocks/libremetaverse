/*
 * Copyright (c) 2006-2016, openmetaverse.co
 * Copyright (c) 2021-2024, Sjofn LLC.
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

using System;
using System.Threading;
using MessagePack;

namespace LibreMetaverse
{
    [MessagePackObject]
    public partial class InventoryNode
    {
        private InventoryNodeDictionary? nodes;

        [Key("Data")]
        public InventoryBase? Data { get; set; }

        [IgnoreMember]
        public InventoryNode? Parent { get; set; }

        [IgnoreMember]
        public InventoryNodeDictionary Nodes
        {
            get => nodes ?? CreateNodes();
            set => nodes = value;
        }

        /// <summary>
        /// Creates the child dictionary on first use. Packet handlers add children from ThreadPool threads,
        /// so two can get here at once for a new folder; only the first dictionary is kept, or the other
        /// thread's child would be added to one that is thrown away.
        /// </summary>
        private InventoryNodeDictionary CreateNodes()
        {
            var created = new InventoryNodeDictionary(this);
            return Interlocked.CompareExchange(ref nodes, created, null) ?? created;
        }

        /// <summary>
        /// For inventory folder nodes specifies weather the folder needs to be
        /// refreshed from the server
        /// </summary>
        [IgnoreMember]
        public bool NeedsUpdate { get; set; } = true;

        /// <summary>
        /// For items: the item's creation date.
        /// For folders: the newest creation date among direct children (not recursive).
        /// </summary>
        [IgnoreMember]
        public DateTime ModifyTime
        {
            get
            {
                if (Data is InventoryItem item)
                    return item.CreationDate;

                if (Data is InventoryFolder)
                {
                    var latest = default(DateTime);
                    foreach (var child in Nodes.Values)
                    {
                        if (child.Data is InventoryItem childItem && childItem.CreationDate > latest)
                            latest = childItem.CreationDate;
                    }
                    return latest;
                }

                return default;
            }
        }

        public InventoryNode()
        {
        }

        /// <param name="data"></param>
        public InventoryNode(InventoryBase data)
        {
            this.Data = data;
        }

        /// <summary>
        /// De-serialization constructor for the InventoryNode Class
        /// </summary>
        public InventoryNode(InventoryBase data, InventoryNode parent)
        {
            this.Data = data;
            this.Parent = parent;

            if (parent != null)
            {
                // Add this node to the collection of parent nodes
                lock (parent.Nodes.SyncRoot) parent.Nodes.Add(data.UUID, this);
            }
        }

        public override string ToString()
        {
            return this.Data?.ToString() ?? "[Empty Node]";
        }
    }
}
