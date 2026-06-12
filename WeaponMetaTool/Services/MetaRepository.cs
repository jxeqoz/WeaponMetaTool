using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using WeaponMetaTool.Models;

namespace WeaponMetaTool.Services
{
    internal sealed class MetaRepository
    {
        private string _weaponMetaPath;
        private string _componentsMetaPath;

        public string WeaponMetaPath { get { return _weaponMetaPath; } }
        public string ComponentsMetaPath { get { return _componentsMetaPath; } }

        public void OpenFiles(string weaponMetaPath, string componentsMetaPath)
        {
            _weaponMetaPath = RequireExistingMetaFile(weaponMetaPath, "weapon.meta");
            _componentsMetaPath = RequireExistingMetaFile(componentsMetaPath, "weaponcomponents.meta");

            XDocument weaponDoc = LoadXml(_weaponMetaPath);
            XDocument componentDoc = LoadXml(_componentsMetaPath);

            if (!FindWeaponInfos(weaponDoc).Any())
            {
                throw new InvalidOperationException("ไฟล์ weapon.meta ไม่มี Item type CWeaponInfo");
            }

            if (componentDoc.Root == null || componentDoc.Root.Name.LocalName != "CWeaponComponentInfoBlob")
            {
                throw new InvalidOperationException("ไฟล์ weaponcomponents.meta ไม่ใช่ CWeaponComponentInfoBlob");
            }
        }

        public IList<string> LoadWeaponNames()
        {
            EnsureOpen();
            XDocument document = LoadXml(_weaponMetaPath);
            return FindWeaponInfos(document)
                .Select(x => ValueOf(x, "Name"))
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public IList<WeaponComponentEntry> LoadComponents()
        {
            EnsureOpen();

            var entries = new Dictionary<string, WeaponComponentEntry>(StringComparer.OrdinalIgnoreCase);
            int order = 0;

            XDocument componentDoc = LoadXml(_componentsMetaPath);
            foreach (XElement item in ComponentItems(componentDoc).ToList())
            {
                string name = Validation.NormalizeComponentName(ValueOf(item, "Name"));
                if (name.Length == 0)
                {
                    continue;
                }

                entries[name] = new WeaponComponentEntry
                {
                    Name = name,
                    Model = Validation.NormalizeModelName(ValueOf(item, "Model")),
                    AttachBone = "gun_root",
                    IsDefault = false,
                    InWeaponMeta = false,
                    Order = order++
                };
            }

            XDocument weaponDoc = LoadXml(_weaponMetaPath);
            foreach (XElement attachPoint in EditableWeaponInfos(weaponDoc).SelectMany(x => AttachPointItems(x)))
            {
                string bone = Validation.NormalizeAttachBone(ValueOf(attachPoint, "AttachBone"));
                XElement components = attachPoint.Element("Components");
                if (components == null)
                {
                    continue;
                }

                foreach (XElement item in components.Elements("Item"))
                {
                    string name = Validation.NormalizeComponentName(ValueOf(item, "Name"));
                    if (name.Length == 0)
                    {
                        continue;
                    }

                    WeaponComponentEntry entry;
                    if (!entries.TryGetValue(name, out entry))
                    {
                        entry = new WeaponComponentEntry
                        {
                            Name = name,
                            Model = string.Empty,
                            Order = order++
                        };
                        entries[name] = entry;
                    }

                    entry.AttachBone = bone;
                    entry.IsDefault = ReadBool(item.Element("Default"));
                    entry.InWeaponMeta = true;
                }
            }

            return entries.Values.OrderBy(x => x.Order).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public void SaveComponents(IList<WeaponComponentEntry> entries, int maxPerAttachPoint)
        {
            EnsureOpen();

            if (entries == null)
            {
                throw new ArgumentNullException("entries");
            }

            if (maxPerAttachPoint < 1 || maxPerAttachPoint > 12)
            {
                throw new InvalidOperationException("จำนวนต่อ AttachPoint ต้องอยู่ระหว่าง 1 ถึง 12");
            }

            var normalized = entries.Select(CloneAndNormalize).ToList();
            Validation.ValidateComponentList(normalized);

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            BackupFile(_weaponMetaPath, stamp);
            BackupFile(_componentsMetaPath, stamp);

            XDocument componentDoc = LoadXml(_componentsMetaPath);
            SaveComponentDocument(componentDoc, normalized);
            SaveXml(componentDoc, _componentsMetaPath);

            XDocument weaponDoc = LoadXml(_weaponMetaPath);
            IList<XElement> targets = EditableWeaponInfos(weaponDoc).ToList();
            if (targets.Count == 0)
            {
                throw new InvalidOperationException("ไม่พบ CWeaponInfo ที่แก้ได้ใน weapon.meta");
            }

            foreach (XElement target in targets)
            {
                ReplaceAttachPoints(target, normalized.Where(x => x.InWeaponMeta).ToList(), maxPerAttachPoint);
            }

            SaveXml(weaponDoc, _weaponMetaPath);
        }

        public string GenerateTestLua(string weaponName, string componentName)
        {
            weaponName = Validation.NormalizeComponentName(weaponName);
            componentName = Validation.NormalizeComponentName(componentName);

            if (!weaponName.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("เลือกชื่อ weapon ก่อน");
            }

            if (componentName.Length == 0)
            {
                throw new InvalidOperationException("กรอกชื่อ component ก่อน");
            }

            return "local ped = PlayerPedId()\r\n" +
                   "GiveWeaponToPed(ped, `" + weaponName + "`, 1, false, true)\r\n" +
                   "Wait(500)\r\n" +
                   "GiveWeaponComponentToPed(ped, `" + weaponName + "`, `" + componentName + "`)\r\n" +
                   "print(HasPedGotWeaponComponent(ped, `" + weaponName + "`, `" + componentName + "`))\r\n";
        }

        private void SaveComponentDocument(XDocument document, IList<WeaponComponentEntry> entries)
        {
            XElement root = document.Root;
            if (root == null)
            {
                throw new InvalidOperationException("weaponcomponents.meta ไม่มี root XML");
            }

            XElement infos = root.Element("Infos");
            if (infos == null)
            {
                infos = new XElement("Infos");
                root.Add(infos);
            }

            var wanted = new HashSet<string>(entries.Select(x => x.Name), StringComparer.OrdinalIgnoreCase);
            foreach (XElement item in ComponentItems(document).ToList())
            {
                string name = Validation.NormalizeComponentName(ValueOf(item, "Name"));
                if (!wanted.Contains(name))
                {
                    item.Remove();
                }
            }

            foreach (WeaponComponentEntry entry in entries.OrderBy(x => x.Order))
            {
                XElement item = ComponentItems(document)
                    .FirstOrDefault(x => string.Equals(ValueOf(x, "Name"), entry.Name, StringComparison.OrdinalIgnoreCase));

                if (item == null)
                {
                    item = CreateComponentInfo(entry);
                    infos.Add(item);
                    continue;
                }

                SetElementValue(item, "Name", entry.Name);
                SetElementValue(item, "Model", entry.Model);
                RemoveDuplicateChildren(item, "Model");
                EnsureComponentDefaults(item);
            }
        }

        private static XElement CreateComponentInfo(WeaponComponentEntry entry)
        {
            return new XElement("Item",
                new XAttribute("type", "CWeaponComponentVariantModelInfo"),
                new XElement("Name", entry.Name),
                new XElement("Model", entry.Model),
                new XElement("LocName", "WCT_INVALID"),
                new XElement("LocDesc", "WCD_INVALID"),
                new XElement("AttachBone"),
                new XElement("AccuracyModifier", new XAttribute("type", "NULL")),
                new XElement("DamageModifier", new XAttribute("type", "NULL")),
                new XElement("bShownOnWheel", new XAttribute("value", "false")),
                new XElement("CreateObject", new XAttribute("value", "false")),
                new XElement("HudDamage", new XAttribute("value", "0")),
                new XElement("HudSpeed", new XAttribute("value", "0")),
                new XElement("HudCapacity", new XAttribute("value", "0")),
                new XElement("HudAccuracy", new XAttribute("value", "0")),
                new XElement("HudRange", new XAttribute("value", "0")),
                new XElement("TintIndexOverride", new XAttribute("value", "0")));
        }

        private static void EnsureComponentDefaults(XElement item)
        {
            EnsureChild(item, "LocName", "WCT_INVALID");
            EnsureChild(item, "LocDesc", "WCD_INVALID");
            EnsureChild(item, "AttachBone", string.Empty);
            EnsureTypedNull(item, "AccuracyModifier");
            EnsureTypedNull(item, "DamageModifier");
            EnsureValueElement(item, "bShownOnWheel", "false");
            EnsureValueElement(item, "CreateObject", "false");
            EnsureValueElement(item, "HudDamage", "0");
            EnsureValueElement(item, "HudSpeed", "0");
            EnsureValueElement(item, "HudCapacity", "0");
            EnsureValueElement(item, "HudAccuracy", "0");
            EnsureValueElement(item, "HudRange", "0");
            EnsureValueElement(item, "TintIndexOverride", "0");
        }

        private static void ReplaceAttachPoints(XElement weaponInfo, IList<WeaponComponentEntry> entries, int maxPerAttachPoint)
        {
            XElement old = weaponInfo.Element("AttachPoints");
            if (old != null)
            {
                old.Remove();
            }

            XElement attachPoints = new XElement("AttachPoints");
            foreach (IGrouping<string, WeaponComponentEntry> group in entries.GroupBy(x => Validation.NormalizeAttachBone(x.AttachBone), StringComparer.OrdinalIgnoreCase))
            {
                List<WeaponComponentEntry> ordered = group.OrderBy(x => x.Order).ToList();
                for (int i = 0; i < ordered.Count; i += maxPerAttachPoint)
                {
                    XElement components = new XElement("Components");
                    foreach (WeaponComponentEntry entry in ordered.Skip(i).Take(maxPerAttachPoint))
                    {
                        components.Add(new XElement("Item",
                            new XElement("Name", entry.Name),
                            new XElement("Default", new XAttribute("value", entry.IsDefault ? "true" : "false"))));
                    }

                    attachPoints.Add(new XElement("Item",
                        new XElement("AttachBone", group.Key),
                        components));
                }
            }

            XElement marker = weaponInfo.Element("GunFeedBone");
            if (marker != null)
            {
                marker.AddBeforeSelf(attachPoints);
            }
            else
            {
                weaponInfo.Add(attachPoints);
            }
        }

        private static IEnumerable<XElement> EditableWeaponInfos(XDocument document)
        {
            List<XElement> weaponInfos = FindWeaponInfos(document).ToList();
            List<XElement> withAttachPoints = weaponInfos.Where(x => x.Element("AttachPoints") != null).ToList();
            return withAttachPoints.Count > 0 ? withAttachPoints : weaponInfos.Take(1);
        }

        private static IEnumerable<XElement> FindWeaponInfos(XDocument document)
        {
            return document.Descendants("Item")
                .Where(x => string.Equals((string)x.Attribute("type"), "CWeaponInfo", StringComparison.OrdinalIgnoreCase) &&
                            x.Element("Name") != null);
        }

        private static IEnumerable<XElement> ComponentItems(XDocument document)
        {
            return document.Descendants("Item")
                .Where(x => string.Equals((string)x.Attribute("type"), "CWeaponComponentVariantModelInfo", StringComparison.OrdinalIgnoreCase));
        }

        private static IEnumerable<XElement> AttachPointItems(XElement weaponInfo)
        {
            XElement attachPoints = weaponInfo.Element("AttachPoints");
            return attachPoints == null ? Enumerable.Empty<XElement>() : attachPoints.Elements("Item");
        }

        private static WeaponComponentEntry CloneAndNormalize(WeaponComponentEntry entry)
        {
            var clone = new WeaponComponentEntry
            {
                Name = Validation.NormalizeComponentName(entry.Name),
                Model = Validation.NormalizeModelName(entry.Model),
                AttachBone = Validation.NormalizeAttachBone(entry.AttachBone),
                IsDefault = entry.IsDefault,
                InWeaponMeta = entry.InWeaponMeta,
                Order = entry.Order
            };

            return clone;
        }

        private static XDocument LoadXml(string path)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            };

            using (XmlReader reader = XmlReader.Create(path, settings))
            {
                return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            }
        }

        private static void SaveXml(XDocument document, string path)
        {
            string temp = path + ".tmp";
            var settings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                Indent = true,
                NewLineChars = "\r\n",
                OmitXmlDeclaration = false
            };

            using (XmlWriter writer = XmlWriter.Create(temp, settings))
            {
                document.Save(writer);
            }

            LoadXml(temp);
            File.Copy(temp, path, true);
            File.Delete(temp);
        }

        private static string RequireExistingMetaFile(string path, string expectedName)
        {
            string fullPath = PathSafety.FullPath(path);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("ไม่พบไฟล์: " + fullPath);
            }

            if (!fullPath.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("เลือกไฟล์ .meta เท่านั้น");
            }

            return fullPath;
        }

        private static string ValueOf(XElement parent, string childName)
        {
            XElement child = parent == null ? null : parent.Element(childName);
            return child == null ? string.Empty : (child.Value ?? string.Empty).Trim();
        }

        private static bool ReadBool(XElement element)
        {
            XAttribute value = element == null ? null : element.Attribute("value");
            bool parsed;
            return value != null && bool.TryParse(value.Value, out parsed) && parsed;
        }

        private static void SetElementValue(XElement parent, string name, string value)
        {
            XElement child = parent.Element(name);
            if (child == null)
            {
                parent.AddFirst(new XElement(name, value));
            }
            else
            {
                child.Value = value;
            }
        }

        private static void RemoveDuplicateChildren(XElement parent, string name)
        {
            foreach (XElement duplicate in parent.Elements(name).Skip(1).ToList())
            {
                duplicate.Remove();
            }
        }

        private static void EnsureChild(XElement parent, string name, string value)
        {
            if (parent.Element(name) == null)
            {
                parent.Add(new XElement(name, value));
            }
        }

        private static void EnsureTypedNull(XElement parent, string name)
        {
            XElement child = parent.Element(name);
            if (child == null)
            {
                parent.Add(new XElement(name, new XAttribute("type", "NULL")));
                return;
            }

            if (child.Attribute("type") == null)
            {
                child.Add(new XAttribute("type", "NULL"));
            }
        }

        private static void EnsureValueElement(XElement parent, string name, string value)
        {
            XElement child = parent.Element(name);
            if (child == null)
            {
                parent.Add(new XElement(name, new XAttribute("value", value)));
                return;
            }

            XAttribute attr = child.Attribute("value");
            if (attr == null)
            {
                child.Add(new XAttribute("value", value));
            }
        }

        private static void BackupFile(string path, string stamp)
        {
            string directory = Path.GetDirectoryName(path);
            string backupDirectory = Path.Combine(directory, "_weapon_meta_tool_backups");
            Directory.CreateDirectory(backupDirectory);
            string backupPath = Path.Combine(backupDirectory, Path.GetFileName(path) + "." + stamp + ".bak");
            File.Copy(path, backupPath, false);
        }

        private void EnsureOpen()
        {
            if (string.IsNullOrWhiteSpace(_weaponMetaPath) || string.IsNullOrWhiteSpace(_componentsMetaPath))
            {
                throw new InvalidOperationException("เลือก weapon.meta และ weaponcomponents.meta ก่อน");
            }
        }
    }
}
