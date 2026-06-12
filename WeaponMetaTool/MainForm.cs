using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WeaponMetaTool.Models;
using WeaponMetaTool.Services;

namespace WeaponMetaTool
{
    public sealed class MainForm : Form
    {
        private readonly MetaRepository _repository = new MetaRepository();
        private readonly BindingList<WeaponComponentEntry> _components = new BindingList<WeaponComponentEntry>();

        private TextBox _weaponMetaTextBox;
        private TextBox _componentsMetaTextBox;
        private ComboBox _weaponComboBox;
        private DataGridView _grid;
        private TextBox _componentTextBox;
        private TextBox _modelTextBox;
        private TextBox _attachBoneTextBox;
        private CheckBox _inWeaponMetaCheckBox;
        private CheckBox _defaultCheckBox;
        private NumericUpDown _maxPerAttachPointNumeric;
        private ToolStripStatusLabel _statusLabel;
        private bool _loading;

        public MainForm()
        {
            InitializeComponent();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SetStatus("เลือกไฟล์ weapon.meta และ weaponcomponents.meta แล้วกดโหลด");
        }

        private void InitializeComponent()
        {
            Text = "Weapon Component Tool";
            Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
            StartPosition = FormStartPosition.CenterScreen;
            Width = 1080;
            Height = 680;
            MinimumSize = new Size(920, 560);

            var root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 4;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 156));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            Controls.Add(root);

            root.Controls.Add(CreateFilePanel(), 0, 0);
            root.Controls.Add(CreateGrid(), 0, 1);
            root.Controls.Add(CreateEditPanel(), 0, 2);
            root.Controls.Add(CreateStatusStrip(), 0, 3);
        }

        private Control CreateFilePanel()
        {
            var panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.Padding = new Padding(10, 8, 10, 6);
            panel.ColumnCount = 4;
            panel.RowCount = 3;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

            _weaponMetaTextBox = new TextBox { Dock = DockStyle.Fill };
            _componentsMetaTextBox = new TextBox { Dock = DockStyle.Fill };
            _weaponComboBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };

            panel.Controls.Add(new Label { Text = "weapon.meta", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            panel.Controls.Add(_weaponMetaTextBox, 1, 0);
            panel.Controls.Add(CreateButton("เลือก", BrowseWeaponMetaClick), 2, 0);

            panel.Controls.Add(new Label { Text = "weaponcomponents.meta", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
            panel.Controls.Add(_componentsMetaTextBox, 1, 1);
            panel.Controls.Add(CreateButton("เลือก", BrowseComponentsMetaClick), 2, 1);
            panel.Controls.Add(CreateButton("โหลด", LoadClick), 3, 1);

            panel.Controls.Add(new Label { Text = "Weapon สำหรับ Lua", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
            panel.Controls.Add(_weaponComboBox, 1, 2);
            panel.Controls.Add(CreateButton("บันทึก", SaveClick), 2, 2);
            panel.Controls.Add(CreateButton("Lua", CopyLuaClick), 3, 2);

            return panel;
        }

        private Control CreateGrid()
        {
            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.Margin = new Padding(10, 4, 10, 4);
            _grid.AutoGenerateColumns = false;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.MultiSelect = false;
            _grid.ReadOnly = true;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.DataSource = _components;
            _grid.SelectionChanged += GridSelectionChanged;

            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Name", HeaderText = "Component", Width = 270 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Model", HeaderText = "Model", Width = 220 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "AttachBone", HeaderText = "AttachBone", Width = 120 });
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "InWeaponMeta", HeaderText = "ใส่ใน weapon.meta", Width = 130 });
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "IsDefault", HeaderText = "Default", Width = 72 });

            return _grid;
        }

        private Control CreateEditPanel()
        {
            var panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.Padding = new Padding(10, 8, 10, 4);
            panel.ColumnCount = 6;
            panel.RowCount = 4;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

            _componentTextBox = new TextBox { Dock = DockStyle.Fill };
            _modelTextBox = new TextBox { Dock = DockStyle.Fill };
            _attachBoneTextBox = new TextBox { Dock = DockStyle.Fill, Text = "gun_root" };
            _inWeaponMetaCheckBox = new CheckBox { Dock = DockStyle.Fill, Text = "เพิ่มเข้า AttachPoints", Checked = true };
            _defaultCheckBox = new CheckBox { Dock = DockStyle.Fill, Text = "Default" };
            _maxPerAttachPointNumeric = new NumericUpDown { Dock = DockStyle.Fill, Minimum = 1, Maximum = 12, Value = 12 };

            panel.Controls.Add(new Label { Text = "Component", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            panel.Controls.Add(_componentTextBox, 1, 0);
            panel.Controls.Add(new Label { Text = "Model", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 0);
            panel.Controls.Add(_modelTextBox, 3, 0);
            panel.Controls.Add(new Label { Text = "AttachBone", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 4, 0);
            panel.Controls.Add(_attachBoneTextBox, 5, 0);

            panel.Controls.Add(new Label { Text = "สูงสุดต่อ AP", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
            panel.Controls.Add(_maxPerAttachPointNumeric, 1, 1);
            panel.Controls.Add(_inWeaponMetaCheckBox, 2, 1);
            panel.SetColumnSpan(_inWeaponMetaCheckBox, 2);
            panel.Controls.Add(_defaultCheckBox, 4, 1);
            panel.SetColumnSpan(_defaultCheckBox, 2);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            actions.Controls.Add(CreateSizedButton("ตั้งชื่อจาก model", 128, AutoNameClick));
            actions.Controls.Add(CreateSizedButton("เพิ่ม", 82, AddClick));
            actions.Controls.Add(CreateSizedButton("แก้ไข", 82, UpdateClick));
            actions.Controls.Add(CreateSizedButton("ลบ", 82, DeleteClick));
            actions.Controls.Add(CreateSizedButton("ขึ้น", 70, MoveUpClick));
            actions.Controls.Add(CreateSizedButton("ลง", 70, MoveDownClick));
            panel.Controls.Add(actions, 0, 2);
            panel.SetColumnSpan(actions, 6);

            var note = new Label();
            note.Dock = DockStyle.Fill;
            note.TextAlign = ContentAlignment.MiddleLeft;
            note.ForeColor = Color.DimGray;
            note.Text = "วิธีใช้: เลือก 2 ไฟล์ > โหลด > กรอก Component/Model > เพิ่ม > บันทึก";
            panel.Controls.Add(note, 0, 3);
            panel.SetColumnSpan(note, 6);

            return panel;
        }

        private Control CreateStatusStrip()
        {
            var strip = new StatusStrip();
            _statusLabel = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            strip.Items.Add(_statusLabel);
            return strip;
        }

        private static Button CreateButton(string text, EventHandler handler)
        {
            return CreateSizedButton(text, 76, handler);
        }

        private static Button CreateSizedButton(string text, int width, EventHandler handler)
        {
            var button = new Button { Text = text, Width = width, Height = 28, Margin = new Padding(3) };
            button.Click += handler;
            return button;
        }

        private void BrowseWeaponMetaClick(object sender, EventArgs e)
        {
            string file = PickMetaFile("เลือก weapon.meta");
            if (file.Length > 0)
            {
                _weaponMetaTextBox.Text = file;
                TryAutoFillComponentsPath(file);
            }
        }

        private void BrowseComponentsMetaClick(object sender, EventArgs e)
        {
            string file = PickMetaFile("เลือก weaponcomponents.meta");
            if (file.Length > 0)
            {
                _componentsMetaTextBox.Text = file;
            }
        }

        private string PickMetaFile(string title)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = title;
                dialog.Filter = "Meta files (*.meta)|*.meta|All files (*.*)|*.*";
                dialog.CheckFileExists = true;
                dialog.Multiselect = false;

                string current = _weaponMetaTextBox.Text;
                if (File.Exists(current))
                {
                    dialog.InitialDirectory = Path.GetDirectoryName(current);
                }

                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : string.Empty;
            }
        }

        private void TryAutoFillComponentsPath(string weaponMetaPath)
        {
            if (!string.IsNullOrWhiteSpace(_componentsMetaTextBox.Text))
            {
                return;
            }

            string candidate = Path.Combine(Path.GetDirectoryName(weaponMetaPath), "weaponcomponents.meta");
            if (File.Exists(candidate))
            {
                _componentsMetaTextBox.Text = candidate;
            }
        }

        private void LoadClick(object sender, EventArgs e)
        {
            try
            {
                _repository.OpenFiles(_weaponMetaTextBox.Text, _componentsMetaTextBox.Text);
                ReloadFromFiles();
                SetStatus("โหลดแล้ว: " + _components.Count + " component");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveClick(object sender, EventArgs e)
        {
            try
            {
                Renumber();
                _repository.SaveComponents(_components.Select(Clone).ToList(), (int)_maxPerAttachPointNumeric.Value);
                ReloadFromFiles();
                SetStatus("บันทึกแล้ว มี backup ใน _weapon_meta_tool_backups");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void ReloadFromFiles()
        {
            _loading = true;

            _components.Clear();
            foreach (WeaponComponentEntry entry in _repository.LoadComponents())
            {
                _components.Add(entry);
            }

            _weaponComboBox.Items.Clear();
            foreach (string name in _repository.LoadWeaponNames())
            {
                _weaponComboBox.Items.Add(name);
            }

            if (_weaponComboBox.Items.Count > 0)
            {
                _weaponComboBox.SelectedIndex = 0;
            }

            _loading = false;

            if (_components.Count > 0)
            {
                _grid.Rows[0].Selected = true;
                FillFields(_components[0]);
            }
            else
            {
                ClearFields();
            }
        }

        private void GridSelectionChanged(object sender, EventArgs e)
        {
            if (_loading)
            {
                return;
            }

            WeaponComponentEntry selected = SelectedEntry();
            if (selected != null)
            {
                FillFields(selected);
            }
        }

        private void AutoNameClick(object sender, EventArgs e)
        {
            string weaponName = _weaponComboBox.SelectedItem as string;
            _componentTextBox.Text = Validation.BuildComponentName(weaponName, _modelTextBox.Text);
        }

        private void AddClick(object sender, EventArgs e)
        {
            try
            {
                WeaponComponentEntry entry = EntryFromFields();
                if (_components.Any(x => string.Equals(x.Name, entry.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException("ชื่อ component ซ้ำ");
                }

                entry.Order = _components.Count;
                _components.Add(entry);
                SelectRow(_components.Count - 1);
                SetStatus("เพิ่ม " + entry.Name + " แล้ว");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void UpdateClick(object sender, EventArgs e)
        {
            try
            {
                int index = SelectedIndex();
                if (index < 0)
                {
                    throw new InvalidOperationException("เลือกแถวที่จะแก้ไขก่อน");
                }

                WeaponComponentEntry entry = EntryFromFields();
                for (int i = 0; i < _components.Count; i++)
                {
                    if (i != index && string.Equals(_components[i].Name, entry.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("ชื่อ component ซ้ำ");
                    }
                }

                entry.Order = _components[index].Order;
                _components[index] = entry;
                Renumber();
                SelectRow(index);
                SetStatus("แก้ไข " + entry.Name + " แล้ว");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void DeleteClick(object sender, EventArgs e)
        {
            try
            {
                int index = SelectedIndex();
                if (index < 0)
                {
                    throw new InvalidOperationException("เลือกแถวที่จะลบก่อน");
                }

                string name = _components[index].Name;
                if (MessageBox.Show(this, "ลบ " + name + " ?", "ยืนยัน", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                _components.RemoveAt(index);
                Renumber();
                SetStatus("ลบ " + name + " แล้ว");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void MoveUpClick(object sender, EventArgs e)
        {
            MoveSelected(-1);
        }

        private void MoveDownClick(object sender, EventArgs e)
        {
            MoveSelected(1);
        }

        private void CopyLuaClick(object sender, EventArgs e)
        {
            try
            {
                string weaponName = _weaponComboBox.SelectedItem as string;
                string componentName = _componentTextBox.Text;
                if (string.IsNullOrWhiteSpace(componentName) && SelectedEntry() != null)
                {
                    componentName = SelectedEntry().Name;
                }

                Clipboard.SetText(_repository.GenerateTestLua(weaponName, componentName));
                SetStatus("คัดลอก Lua ทดสอบแล้ว");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private WeaponComponentEntry EntryFromFields()
        {
            var entry = new WeaponComponentEntry
            {
                Name = Validation.NormalizeComponentName(_componentTextBox.Text),
                Model = Validation.NormalizeModelName(_modelTextBox.Text),
                AttachBone = Validation.NormalizeAttachBone(_attachBoneTextBox.Text),
                InWeaponMeta = _inWeaponMetaCheckBox.Checked,
                IsDefault = _defaultCheckBox.Checked
            };

            Validation.ValidateComponent(entry);
            return entry;
        }

        private void FillFields(WeaponComponentEntry entry)
        {
            _componentTextBox.Text = entry.Name;
            _modelTextBox.Text = entry.Model;
            _attachBoneTextBox.Text = string.IsNullOrWhiteSpace(entry.AttachBone) ? "gun_root" : entry.AttachBone;
            _inWeaponMetaCheckBox.Checked = entry.InWeaponMeta;
            _defaultCheckBox.Checked = entry.IsDefault;
        }

        private void ClearFields()
        {
            _componentTextBox.Clear();
            _modelTextBox.Clear();
            _attachBoneTextBox.Text = "gun_root";
            _inWeaponMetaCheckBox.Checked = true;
            _defaultCheckBox.Checked = false;
        }

        private WeaponComponentEntry SelectedEntry()
        {
            return _grid.CurrentRow == null ? null : _grid.CurrentRow.DataBoundItem as WeaponComponentEntry;
        }

        private int SelectedIndex()
        {
            WeaponComponentEntry entry = SelectedEntry();
            return entry == null ? -1 : _components.IndexOf(entry);
        }

        private void MoveSelected(int direction)
        {
            int index = SelectedIndex();
            int next = index + direction;
            if (index < 0 || next < 0 || next >= _components.Count)
            {
                return;
            }

            WeaponComponentEntry item = _components[index];
            _components.RemoveAt(index);
            _components.Insert(next, item);
            Renumber();
            SelectRow(next);
        }

        private void SelectRow(int index)
        {
            if (index < 0 || index >= _grid.Rows.Count)
            {
                return;
            }

            _grid.ClearSelection();
            _grid.Rows[index].Selected = true;
            _grid.CurrentCell = _grid.Rows[index].Cells[0];
        }

        private void Renumber()
        {
            for (int i = 0; i < _components.Count; i++)
            {
                _components[i].Order = i;
            }

            _grid.Refresh();
        }

        private static WeaponComponentEntry Clone(WeaponComponentEntry source)
        {
            return new WeaponComponentEntry
            {
                Name = source.Name,
                Model = source.Model,
                AttachBone = source.AttachBone,
                InWeaponMeta = source.InWeaponMeta,
                IsDefault = source.IsDefault,
                Order = source.Order
            };
        }

        private void SetStatus(string message)
        {
            _statusLabel.Text = message;
        }

        private void ShowError(Exception ex)
        {
            SetStatus(ex.Message);
            MessageBox.Show(this, ex.Message, "Weapon Component Tool", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
