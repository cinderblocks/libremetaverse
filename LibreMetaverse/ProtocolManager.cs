/*
 * Copyright (c) 2006-2016, openmetaverse.co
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
using System.Collections.Generic;
using System.IO;

namespace LibreMetaverse
{    
    /// <summary>
    /// 
    /// </summary>
	public enum FieldType
	{
        /// <summary>Unsigned 8-bit integer</summary>
		U8,
        /// <summary>Unsigned 16-bit integer</summary>
		U16,
        /// <summary>Unsigned 32-bit integer</summary>
		U32,
        /// <summary>Unsigned 64-bit integer</summary>
		U64,
        /// <summary>Signed 8-bit integer</summary>
		S8,
        /// <summary>Signed 16-bit integer</summary>
		S16,
        /// <summary>Signed 32-bit integer</summary>
		S32,
        /// <summary>32-bit floating point number</summary>
		F32,
        /// <summary>64-bit floating point number</summary>
		F64,
        /// <summary>A 16-byte UUID</summary>
		UUID,
        /// <summary>A single-byte boolean</summary>
		BOOL,
        /// <summary>A three-component single-precision vector</summary>
		Vector3,
        /// <summary>A three-component double-precision vector</summary>
		Vector3d,
        /// <summary>A four-component single-precision vector</summary>
		Vector4,
        /// <summary>A rotation, as four single-precision floats</summary>
		Quaternion,
        /// <summary>A 4-byte IPv4 address</summary>
		IPADDR,
        /// <summary>A 2-byte IP port number</summary>
		IPPORT,
        /// <summary>Variable-length data, prefixed by a 1- or 2-byte length (the field's declared
        /// <see cref="MapField.Count"/>)</summary>
		Variable,
        /// <summary>Fixed-length raw data, whose exact byte length is the field's declared
        /// <see cref="MapField.Count"/></summary>
		Fixed,
        /// <summary>A block that appears exactly once (used as a block's repeat count in the
        /// message template, not as a field's data type)</summary>
		Single,
        /// <summary>A block that repeats a fixed, declared number of times (used as a block's
        /// repeat count in the message template, not as a field's data type)</summary>
		Multiple
	}

    /// <summary>
    /// 
    /// </summary>
	public class MapField : IComparable
	{
        /// <summary>This field's position in the keyword table, a unique index assigned by hashing
        /// its name (see <see cref="ProtocolManager.KeywordPositions"/>)</summary>
		public int KeywordPosition;
        /// <summary>The field's name</summary>
		public string Name = string.Empty;
        /// <summary>The field's data type</summary>
		public FieldType Type;
        /// <summary>For a <see cref="FieldType.Variable"/> field, the byte length of its length
        /// prefix (1 or 2); for a <see cref="FieldType.Fixed"/> field, its exact byte length;
        /// unused for every other type</summary>
		public int Count;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="obj"></param>
        /// <returns></returns>
        public int CompareTo(object? obj)
        {
            if (obj == null) return 1;
            if (obj is not MapField temp) throw new ArgumentException("Object is not a MapField", nameof(obj));

            if (KeywordPosition > temp.KeywordPosition)
            {
                return 1;
            }

            if (temp.KeywordPosition == KeywordPosition)
            {
                return 0;
            }
            return -1;
        }
	}

    /// <summary>
    /// 
    /// </summary>
	public class MapBlock : IComparable
	{
        /// <summary>This block's position in the keyword table, a unique index assigned by hashing
        /// its name (see <see cref="ProtocolManager.KeywordPositions"/>)</summary>
		public int KeywordPosition;
        /// <summary>The block's name</summary>
		public string Name = string.Empty;
        /// <summary>How many times the block repeats: 1 for a Single block, a declared count for
        /// a Multiple block, or -1 for a Variable block</summary>
		public int Count;
        /// <summary>The block's fields, in declared order</summary>
		public List<MapField> Fields = new List<MapField>();

        /// <summary>
        /// 
        /// </summary>
        /// <param name="obj"></param>
        /// <returns></returns>
        public int CompareTo(object? obj)
        {
            if (obj == null) return 1;
            if (obj is not MapBlock temp) throw new ArgumentException("Object is not a MapBlock", nameof(obj));

            if (KeywordPosition > temp.KeywordPosition)
            {
                return 1;
            }
            if (temp.KeywordPosition == KeywordPosition)
            {
                return 0;
            }
            return -1;
        }
	}

    /// <summary>
    /// 
    /// </summary>
	public class MapPacket
	{
        /// <summary>The packet's numeric message ID</summary>
		public ushort ID;
        /// <summary>The packet's name</summary>
		public string Name = string.Empty;
        /// <summary>How the packet's ID is encoded on the wire</summary>
		public PacketFrequency Frequency;
        /// <summary>Whether this packet may only be sent over a trusted (simulator-to-simulator or
        /// simulator-to-dataserver) circuit, never to or from an ordinary viewer</summary>
		public bool Trusted;
        /// <summary>Whether the packet's body may be zerocoded</summary>
		public bool Encoded;
        /// <summary>The packet's blocks, in declared order</summary>
		public List<MapBlock> Blocks = new List<MapBlock>();
	}

    /// <summary>
    /// 
    /// </summary>
	public class ProtocolManager
	{
        /// <summary>The byte size of each field type that has a fixed size; <see cref="FieldType.Variable"/>
        /// and <see cref="FieldType.Fixed"/> are given negative sentinel sizes since their actual
        /// length isn't determined by the type alone</summary>
		public Dictionary<FieldType, int> TypeSizes;
        /// <summary>Every packet, block, and field name seen so far, mapped to its assigned
        /// keyword-table position</summary>
		public Dictionary<string, int> KeywordPositions;
        /// <summary>Every Low-frequency packet, indexed by its numeric ID</summary>
		public MapPacket[] LowMaps;
        /// <summary>Every Medium-frequency packet, indexed by its numeric ID</summary>
		public MapPacket[] MediumMaps;
        /// <summary>Every High-frequency packet, indexed by its numeric ID</summary>
		public MapPacket[] HighMaps;

        private GridClient Client;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="mapFile"></param>
        /// <param name="client"></param>
		public ProtocolManager(string mapFile, GridClient client)
		{
            Client = client;

			// Initialize the map arrays
			LowMaps = new MapPacket[65536];
			MediumMaps = new MapPacket[256];
			HighMaps = new MapPacket[256];

			// Build the type size hash table
		    TypeSizes = new Dictionary<FieldType, int>
		    {
		        {FieldType.U8, 1},
		        {FieldType.U16, 2},
		        {FieldType.U32, 4},
		        {FieldType.U64, 8},
		        {FieldType.S8, 1},
		        {FieldType.S16, 2},
		        {FieldType.S32, 4},
		        {FieldType.F32, 4},
		        {FieldType.F64, 8},
		        {FieldType.UUID, 16},
		        {FieldType.BOOL, 1},
		        {FieldType.Vector3, 12},
		        {FieldType.Vector3d, 24},
		        {FieldType.Vector4, 16},
		        {FieldType.Quaternion, 16},
		        {FieldType.IPADDR, 4},
		        {FieldType.IPPORT, 2},
		        {FieldType.Variable, -1},
		        {FieldType.Fixed, -2}
		    };

		    KeywordPositions = new Dictionary<string, int>();
			LoadMapFile(mapFile);
		}

        /// <summary>
        /// 
        /// </summary>
        /// <param name="command"></param>
        /// <returns></returns>
		public MapPacket Command(string command)
		{
			foreach (MapPacket map in HighMaps)
			{
			    if (map == null) continue;

			    if (command == map.Name)
			    {
			        return map;
			    }
			}

			foreach (MapPacket map in MediumMaps)
			{
			    if (map == null) continue;

			    if (command == map.Name)
			    {
			        return map;
			    }
			}

			foreach (MapPacket map in LowMaps)
			{
			    if (map == null) continue;

			    if (command == map.Name)
			    {
			        return map;
			    }
			}

			throw new Exception("Cannot find map for command \"" + command + "\"");
		}

        /// <summary>
        /// 
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public MapPacket? Command(byte[] data)
		{
			ushort command;

			if (data.Length < 5)
			{
                return null;
			}

			if (data[4] == 0xFF)
			{
				if ((byte)data[5] == 0xFF)
				{
					// Low frequency
					command = (ushort)(data[6] * 256 + data[7]);
					return Command(command, PacketFrequency.Low);
				}
				else
				{
					// Medium frequency
					command = (ushort)data[5];
					return Command(command, PacketFrequency.Medium);
				}
			}
			else
			{
				// High frequency
				command = (ushort)data[4];
				return Command(command, PacketFrequency.High);
			}
		}

        /// <summary>
        /// 
        /// </summary>
        /// <param name="command"></param>
        /// <param name="frequency"></param>
        /// <returns></returns>
		public MapPacket Command(ushort command, PacketFrequency frequency)
		{
			switch (frequency)
			{
				case PacketFrequency.High:
					return HighMaps[command];
				case PacketFrequency.Medium:
					return MediumMaps[command];
				case PacketFrequency.Low:
					return LowMaps[command];
			}

			throw new Exception("Cannot find map for command \"" + command + "\" with frequency \"" + frequency + "\"");
		}

        /// <summary>
        /// 
        /// </summary>
		public void PrintMap()
		{
			PrintOneMap(LowMaps,    "Low   ");
			PrintOneMap(MediumMaps, "Medium");
			PrintOneMap(HighMaps,   "High  ");
		}

        /// <summary>
        /// 
        /// </summary>
        /// <param name="map"></param>
        /// <param name="frequency"></param>
		private void PrintOneMap(MapPacket[] map, string frequency) {
			int i;

			for (i = 0; i < map.Length; ++i)
			{
				if (map[i] != null)
				{
					Console.WriteLine("{0} {1,5} - {2} - {3} - {4}", frequency, i, map[i].Name,
						map[i].Trusted ? "Trusted" : "Untrusted",
						map[i].Encoded ? "Unencoded" : "Zerocoded");

					foreach (MapBlock block in map[i].Blocks)
					{
						if (block.Count == -1) 
						{
							Console.WriteLine("\t{0,4} {1} (Variable)", block.KeywordPosition, block.Name);
						} 
						else 
						{
							Console.WriteLine("\t{0,4} {1} ({2})", block.KeywordPosition, block.Name, block.Count);
						}

						foreach (MapField field in block.Fields)
						{
							Console.WriteLine("\t\t{0,4} {1} ({2} / {3})", field.KeywordPosition, field.Name,
								field.Type, field.Count);
						}
					}
				}
			}
		}

        /// <summary>
        /// 
        /// </summary>
        /// <param name="mapFile"></param>
        /// <param name="outputFile"></param>
		public static void DecodeMapFile(string mapFile, string outputFile)
		{
			byte magicKey = 0;
			byte[] buffer = new byte[2048];

		    try
            {
                using (BinaryReader map = new BinaryReader(new FileStream(mapFile, FileMode.Open)))
                {
                    using (BinaryWriter output = new BinaryWriter(new FileStream(outputFile, FileMode.CreateNew)))
                    {
                        int nread;
                        while ((nread = map.Read(buffer, 0, 2048)) != 0)
                        {
                            for (int i = 0; i < nread; ++i)
                            {
                                buffer[i] ^= magicKey;
                                magicKey += 43;
                            }

                            output.Write(buffer, 0, nread);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception("Map file error", e);
            }
		}

        /// <summary>
        /// 
        /// </summary>
        /// <param name="mapFile"></param>
		private void LoadMapFile(string mapFile)
		{
			ushort low = 1;
			ushort medium = 1;
			ushort high = 1;

            // Load the protocol map file
            try
            {
                using (FileStream map = new FileStream(mapFile, FileMode.Open, FileAccess.Read))
                {
                    using (StreamReader r = new StreamReader(map))
                    {
                        r.BaseStream.Seek(0, SeekOrigin.Begin);
                        bool inPacket = false;
                        bool inBlock = false;
                        MapPacket? currentPacket = null;
                        MapBlock? currentBlock = null;
                        char[] trimArray = new char[] { ' ', '\t' };

                        // While not at the end of the file
                        while (r.Peek() > -1)
                        {
                            #region ParseMap

                            var newline = r.ReadLine() ?? string.Empty;
                            var trimmedline = System.Text.RegularExpressions.Regex.Replace(newline, @"\s+", " ");
                            trimmedline = trimmedline.Trim(trimArray);

                            if (!inPacket)
                            {
                                // Outside of all packet blocks

                                if (trimmedline == "{")
                                {
                                    inPacket = true;
                                }
                            }
                            else
                            {
                                // Inside of a packet block

                                if (!inBlock)
                                {
                                    // Inside a packet block, outside of the blocks

                                    if (trimmedline == "{")
                                    {
                                        inBlock = true;
                                    }
                                    else if (trimmedline == "}")
                                    {
                                        // Reached the end of the packet
                                        currentPacket?.Blocks.Sort();
                                        inPacket = false;
                                    }
                                    else
                                    {
                                        // The packet header
                                        #region ParsePacketHeader

                                        // Splice the string in to tokens
                                        string[] tokens = trimmedline.Split(new char[] { ' ', '\t' });

                                        if (tokens.Length <= 3) continue;

                                        //Hash packet name to insure correct keyword ordering
                                        KeywordPosition(tokens[0]);

                                        if (tokens[1] == "Fixed")
                                        {
                                            // Remove the leading "0x"
                                            if (tokens[2].Substring(0, 2) == "0x")
                                            {
                                                tokens[2] = tokens[2].Substring(2, tokens[2].Length - 2);
                                            }

                                            uint fixedID = uint.Parse(tokens[2], System.Globalization.NumberStyles.HexNumber);
                                            // Truncate the id to a short
                                            fixedID ^= 0xFFFF0000;
                                            LowMaps[fixedID] = new MapPacket
                                            {
                                                ID = (ushort) fixedID,
                                                Frequency = PacketFrequency.Low,
                                                Name = tokens[0],
                                                Trusted = (tokens[3] == "Trusted"),
                                                Encoded = (tokens[4] == "Zerocoded"),
                                                Blocks = new List<MapBlock>()
                                            };

                                            currentPacket = LowMaps[fixedID];
                                        }
                                        else if (tokens[1] == "Low")
                                        {
                                            LowMaps[low] = new MapPacket
                                            {
                                                ID = low,
                                                Frequency = PacketFrequency.Low,
                                                Name = tokens[0],
                                                Trusted = (tokens[2] == "Trusted"),
                                                Encoded = (tokens[3] == "Zerocoded"),
                                                Blocks = new List<MapBlock>()
                                            };

                                            currentPacket = LowMaps[low];

                                            low++;
                                        }
                                        else if (tokens[1] == "Medium")
                                        {
                                            MediumMaps[medium] = new MapPacket
                                            {
                                                ID = medium,
                                                Frequency = PacketFrequency.Medium,
                                                Name = tokens[0],
                                                Trusted = (tokens[2] == "Trusted"),
                                                Encoded = (tokens[3] == "Zerocoded"),
                                                Blocks = new List<MapBlock>()
                                            };

                                            currentPacket = MediumMaps[medium];

                                            medium++;
                                        }
                                        else if (tokens[1] == "High")
                                        {
                                            HighMaps[high] = new MapPacket
                                            {
                                                ID = high,
                                                Frequency = PacketFrequency.High,
                                                Name = tokens[0],
                                                Trusted = (tokens[2] == "Trusted"),
                                                Encoded = (tokens[3] == "Zerocoded"),
                                                Blocks = new List<MapBlock>()
                                            };

                                            currentPacket = HighMaps[high];

                                            high++;
                                        }
                                        else
                                        {
                                            Logger.Error("Unknown packet frequency", Client);
                                        }

                                        #endregion
                                    }
                                }
                                else
                                {
                                    if (trimmedline.Length > 0 && trimmedline.Substring(0, 1) == "{")
                                    {
                                        // A field
                                        #region ParseField

                                        MapField field = new MapField();

                                        // Splice the string in to tokens
                                        string[] tokens = trimmedline.Split(new char[] { ' ', '\t' });

                                        field.Name = tokens[1];
                                        field.KeywordPosition = KeywordPosition(field.Name);
                                        field.Type = (FieldType)Enum.Parse(typeof(FieldType), tokens[2], true);

                                        if (tokens[3] != "}")
                                        {
                                            field.Count = int.Parse(tokens[3]);
                                        }
                                        else
                                        {
                                            field.Count = 1;
                                        }

                                        // Save this field to the current block
                                        if (currentBlock != null) currentBlock.Fields.Add(field);

                                        #endregion
                                    }
                                    else if (trimmedline == "}")
                                    {
                                        currentBlock?.Fields.Sort();
                                        inBlock = false;
                                    }
                                    else if (trimmedline.Length != 0 && trimmedline.Substring(0, 2) != "//")
                                    {
                                        // The block header
                                        #region ParseBlockHeader

                                        currentBlock = new MapBlock();

                                        // Splice the string in to tokens
                                        string[] tokens = trimmedline.Split(new char[] { ' ', '\t' });

                                        currentBlock.Name = tokens[0];
                                        currentBlock.KeywordPosition = KeywordPosition(currentBlock.Name);
                                        currentBlock.Fields = new List<MapField>();
                                        if (currentPacket != null) currentPacket.Blocks.Add(currentBlock);

                                        if (tokens[1] == "Single")
                                        {
                                            currentBlock.Count = 1;
                                        }
                                        else if (tokens[1] == "Multiple")
                                        {
                                            currentBlock.Count = int.Parse(tokens[2]);
                                        }
                                        else if (tokens[1] == "Variable")
                                        {
                                            currentBlock.Count = -1;
                                        }
                                        else
                                        {
                                            Logger.Error("Unknown block frequency", Client);
                                        }

                                        #endregion
                                    }
                                }
                            }

                            #endregion
                        }
                    }

                }
            }
            catch (Exception e)
            {
                throw new Exception("Map file parsing error", e);
            }
		}

		private int KeywordPosition(string keyword)
		{
            if (KeywordPositions.TryGetValue(keyword, out var position))
            {
                return position;
            }

            int hash = 0;
            for (int i = 1; i < keyword.Length; i++)
            {
                hash = (hash + (int)(keyword[i])) * 2;
            }
            hash *= 2;
            hash &= 0x1FFF;

            int startHash = hash;

            while (KeywordPositions.ContainsValue(hash))
            {
                hash++;
                hash &= 0x1FFF;
                if (hash == startHash)
                {
                    //Give up looking, went through all values and they were all taken.
                    throw new Exception("All hash values are taken. Failed to add keyword: " + keyword);
                }
            }

            KeywordPositions[keyword] = hash;
            return hash;
		}
	}
}

