using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using WeaponMetaTool.Models;

namespace WeaponMetaTool.Services
{
    internal static class Validation
    {
        private static readonly Regex ComponentNameRegex = new Regex(@"^COMPONENT_[A-Z0-9_]{1,96}$", RegexOptions.Compiled);
        private static readonly Regex ModelRegex = new Regex(@"^[A-Za-z0-9_@.-]{1,96}$", RegexOptions.Compiled);
        private static readonly Regex BoneRegex = new Regex(@"^[A-Za-z0-9_@.-]{0,96}$", RegexOptions.Compiled);

        public static string NormalizeComponentName(string value)
        {
            return (value ?? string.Empty).Trim().ToUpperInvariant();
        }

        public static string NormalizeModelName(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        public static string NormalizeAttachBone(string value)
        {
            value = (value ?? string.Empty).Trim();
            return value.Length == 0 ? "gun_root" : value;
        }

        public static void ValidateComponent(WeaponComponentEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException("entry");
            }

            entry.Name = NormalizeComponentName(entry.Name);
            entry.Model = NormalizeModelName(entry.Model);
            entry.AttachBone = NormalizeAttachBone(entry.AttachBone);

            if (!ComponentNameRegex.IsMatch(entry.Name))
            {
                throw new InvalidOperationException("ชื่อ component ต้องเป็นรูปแบบเช่น COMPONENT_POOLCUE_LV1");
            }

            if (!ModelRegex.IsMatch(entry.Model))
            {
                throw new InvalidOperationException("ชื่อ model ใช้ได้เฉพาะตัวอักษร ตัวเลข _ @ . และ -");
            }

            if (!BoneRegex.IsMatch(entry.AttachBone))
            {
                throw new InvalidOperationException("Attach bone มีตัวอักษรที่ไม่ถูกต้อง");
            }
        }

        public static void ValidateComponentList(IList<WeaponComponentEntry> entries)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < entries.Count; i++)
            {
                ValidateComponent(entries[i]);

                if (!seen.Add(entries[i].Name))
                {
                    throw new InvalidOperationException("ชื่อ component ซ้ำ: " + entries[i].Name);
                }
            }
        }

        public static string BuildComponentName(string weaponName, string modelName)
        {
            string weapon = NormalizeComponentSeed(weaponName);
            string model = NormalizeComponentSeed(modelName);

            if (weapon.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                weapon = weapon.Substring("WEAPON_".Length);
            }

            if (weapon.Length == 0)
            {
                weapon = "WEAPON";
            }

            if (model.Length == 0)
            {
                model = "SKIN";
            }

            string prefix = "COMPONENT_" + weapon + "_";
            if (model.StartsWith(weapon + "_", StringComparison.OrdinalIgnoreCase))
            {
                model = model.Substring(weapon.Length + 1);
            }

            string result = prefix + model;
            if (result.Length > 96)
            {
                result = result.Substring(0, 96).TrimEnd('_');
            }

            return result;
        }

        private static string NormalizeComponentSeed(string value)
        {
            value = (value ?? string.Empty).Trim().ToUpperInvariant();
            value = Regex.Replace(value, @"[^A-Z0-9]+", "_");
            value = Regex.Replace(value, @"_+", "_").Trim('_');
            return value;
        }
    }
}
