namespace WeaponMetaTool.Models
{
    public sealed class WeaponComponentEntry
    {
        public string Name { get; set; }
        public string Model { get; set; }
        public string AttachBone { get; set; }
        public bool IsDefault { get; set; }
        public bool InWeaponMeta { get; set; }
        public int Order { get; set; }
    }
}
