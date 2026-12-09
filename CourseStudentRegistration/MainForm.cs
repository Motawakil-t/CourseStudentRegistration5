using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Drawing.Printing;
using CourseStudentRegistration.Data;
using CourseStudentRegistration.Models;
using CourseStudentRegistration.UI;

namespace CourseStudentRegistration
{
    public sealed class MainForm : Form
    {
        private readonly DatabaseHelper _db = new DatabaseHelper();
        private readonly PrivateFontCollection _privateFonts = new PrivateFontCollection();
        private FontFamily _fontFamily;
        private Font _normalFont;
        private Font _smallFont;
        private Font _boldFont;

        private string _language = "fa-AF";
        private string _displayCurrency = "AFN";
        private decimal _usdToAfn = 66.80m;
        private bool _ready;

        private TabControl _tabs;
        private Label _lblDatabase;
        private Label _lblHeaderDate;
        private Label _lblHeaderCurrency;
        private Label _lblOverviewStudents;
        private Label _lblOverviewCourses;
        private Label _lblOverviewEnrollments;
        private Label _lblOverviewBalance;
        private Label _lblOverviewCollected;
        private DataTable _printingData;

        private DataGridView _gridRecentPayments;
        private DataGridView _gridStudents;
        private DataGridView _gridCourses;
        private DataGridView _gridEnrollments;
        private DataGridView _gridPayments;
        private DataGridView _gridOutstanding;

        private TextBox _txtStudentSearch;
        private TextBox _txtStudentName;
        private TextBox _txtGuardian;
        private TextBox _txtStudentPhone;
        private TextBox _txtAlternatePhone;
        private TextBox _txtEmail;
        private TextBox _txtAddress;
        private TextBox _txtStudentNotes;
        private ActionButton _btnStudentSave;
        private ActionButton _btnStudentArchive;
        private ActionButton _btnStudentClear;
        private int _editingStudentId;
        private bool _editingStudentActive = true;

        private TextBox _txtCourseSearch;
        private TextBox _txtCourseCode;
        private TextBox _txtCourseName;
        private NumericUpDown _numCourseWeeks;
        private NumericUpDown _numCourseFee;
        private ComboBox _cmbCourseCurrency;
        private TextBox _txtCourseDescription;
        private ActionButton _btnCourseSave;
        private ActionButton _btnCourseArchive;
        private ActionButton _btnCourseClear;
        private int _editingCourseId;
        private bool _editingCourseActive = true;

        private ComboBox _cmbRegStudent;
        private ComboBox _cmbRegCourse;
        private ComboBox _cmbRegShift;
        private TextBox _txtRegInstructor;
        private NumericUpDown _numRegFee;
        private ComboBox _cmbRegCurrency;
        private ComboBox _cmbRegStatus;
        private DateTimePicker _dtpRegDate;
        private TextBox _txtRegNotes;
        private TextBox _txtRegSearch;

        private ComboBox _cmbPayEnrollment;
        private NumericUpDown _numPayAmount;
        private ComboBox _cmbPayCurrency;
        private NumericUpDown _numPayRate;
        private DateTimePicker _dtpPayDate;
        private ComboBox _cmbPayMethod;
        private TextBox _txtPayReference;
        private TextBox _txtPayNotes;
        private TextBox _txtPaySearch;

        private TextBox _txtReportSearch;
        private ComboBox _cmbSettingsLanguage;
        private ComboBox _cmbSettingsCurrency;
        private NumericUpDown _numUsdRate;
        private Label _lblSettingsRateNote;

        private ActionButton _btnNewRegistration;
        private ActionButton _btnNewCourse;
        private ActionButton _btnExportPayments;
        private ActionButton _btnExportBalances;
        private ActionButton _btnPrintRegistration;

        private readonly Dictionary<string, Dictionary<string, string>> _translations = BuildTranslations();

        public MainForm()
        {
            LoadFont();
            Text = "Course Registration Manager";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1120, 760);
            Size = new Size(1480, 940);
            BackColor = UiColors.Background;
            ForeColor = UiColors.Text;
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
            Font = _normalFont;
            DoubleBuffered = true;

            BuildInterface();
            LoadSettingsAndDatabase();
            ApplyLocalization();
            ReloadAll();
            _ready = true;
        }

        private void LoadFont()
        {
            string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
            string regular = Path.Combine(assets, "Vazirmatn-400.ttf");
            string bold = Path.Combine(assets, "Vazirmatn-700.ttf");
            try
            {
                if (File.Exists(regular)) _privateFonts.AddFontFile(regular);
                if (File.Exists(bold)) _privateFonts.AddFontFile(bold);
                if (_privateFonts.Families.Length > 0)
                    _fontFamily = _privateFonts.Families[0];
            }
            catch
            {
                _fontFamily = null;
            }

            if (_fontFamily == null)
            {
                try { _fontFamily = new FontFamily("Vazirmatn"); }
                catch { _fontFamily = new FontFamily("Tahoma"); }
            }

            _normalFont = new Font(_fontFamily, 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            _smallFont = new Font(_fontFamily, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            _boldFont = new Font(_fontFamily, 10f, FontStyle.Bold, GraphicsUnit.Point);
        }

        private void BuildInterface()
        {
            BackdropPanel root = new BackdropPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 18) };
            Controls.Add(root);

            Panel header = BuildHeader();
            header.Dock = DockStyle.Top;

            _tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                DrawMode = TabDrawMode.OwnerDrawFixed,
                ItemSize = new Size(142, 43),
                SizeMode = TabSizeMode.Fixed,
                RightToLeft = RightToLeft.Yes,
                RightToLeftLayout = true,
                Font = _boldFont,
                Padding = new Point(12, 6)
            };
            _tabs.DrawItem += Tabs_DrawItem;
            _tabs.SelectedIndexChanged += (s, e) => { if (_ready) RefreshCurrentPage(); };
            root.Controls.Add(_tabs);
            root.Controls.Add(header);
            header.BringToFront();

            AddTab("nav_overview", BuildOverviewPage());
            AddTab("nav_registrations", BuildRegistrationsPage());
            AddTab("nav_students", BuildStudentsPage());
            AddTab("nav_courses", BuildCoursesPage());
            AddTab("nav_payments", BuildPaymentsPage());
            AddTab("nav_reports", BuildReportsPage());
            AddTab("nav_settings", BuildSettingsPage());
        }

        private Panel BuildHeader()
        {
            Panel header = new Panel { Height = 96, BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 14) };
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                RightToLeft = RightToLeft.Yes,
                BackColor = Color.Transparent
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            header.Controls.Add(layout);

            FlowLayoutPanel brand = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 8, 0, 0)
            };
            Panel mark = new Panel { Width = 54, Height = 54, Margin = new Padding(0, 2, 14, 0) };
            mark.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, mark.Width - 1, mark.Height - 1);
                using (System.Drawing.Drawing2D.GraphicsPath path = GlassSurface.Rounded(r, 15))
                using (System.Drawing.Drawing2D.LinearGradientBrush brush = new System.Drawing.Drawing2D.LinearGradientBrush(r, UiColors.Blue, UiColors.Navy, 35f))
                using (Pen pen = new Pen(Color.FromArgb(120, UiColors.Cyan), 1f))
                {
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.DrawPath(pen, path);
                }
                TextRenderer.DrawText(e.Graphics, "CR", _boldFont, r, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            brand.Controls.Add(mark);

            Panel titles = new Panel { Width = 400, Height = 58, Margin = new Padding(0, 0, 0, 0), BackColor = Color.Transparent };
            Label title = MakeLabel("app_title", 16f, true);
            title.Location = new Point(0, 3);
            title.Size = new Size(390, 30);
            Label subtitle = MakeLabel("app_subtitle", 8.5f, false, UiColors.Muted);
            subtitle.Location = new Point(0, 33);
            subtitle.Size = new Size(390, 22);
            titles.Controls.Add(title);
            titles.Controls.Add(subtitle);
            brand.Controls.Add(titles);
            layout.Controls.Add(brand, 0, 0);

            FlowLayoutPanel meta = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 14, 0, 0)
            };
            GlassSurface status = new GlassSurface { Width = 165, Height = 46, CornerRadius = 12, Padding = new Padding(12, 3, 12, 3), Margin = new Padding(0, 0, 10, 0) };
            _lblDatabase = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = UiColors.Cyan, Font = _smallFont, AutoEllipsis = true };
            status.Controls.Add(_lblDatabase);
            meta.Controls.Add(status);

            GlassSurface dateCard = new GlassSurface { Width = 145, Height = 46, CornerRadius = 12, Padding = new Padding(10, 3, 10, 3), Margin = new Padding(0, 0, 10, 0) };
            _lblHeaderDate = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = UiColors.Text, Font = _smallFont };
            dateCard.Controls.Add(_lblHeaderDate);
            meta.Controls.Add(dateCard);
            GlassSurface currencyCard = new GlassSurface { Width = 185, Height = 46, CornerRadius = 12, Padding = new Padding(10, 3, 10, 3), Margin = new Padding(0, 0, 10, 0) };
            _lblHeaderCurrency = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = UiColors.Cyan, Font = _smallFont };
            currencyCard.Controls.Add(_lblHeaderCurrency);
            meta.Controls.Add(currencyCard);
            layout.Controls.Add(meta, 1, 0);
            return header;
        }

        private void AddTab(string key, TabPage page)
        {
            page.Tag = key;
            page.Text = T(key);
            page.BackColor = UiColors.Background;
            page.UseVisualStyleBackColor = false;
            _tabs.TabPages.Add(page);
        }

        private TabPage CreatePage()
        {
            return new TabPage { BackColor = UiColors.Background, Padding = new Padding(10), UseVisualStyleBackColor = false };
        }

        private TabPage BuildOverviewPage()
        {
            TabPage page = CreatePage();
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Color.Transparent };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            Panel intro = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Label heading = MakeLabel("overview_title", 15f, true);
            heading.Location = new Point(0, 3);
            heading.Size = new Size(560, 34);
            Label caption = MakeLabel("overview_caption", 9f, false, UiColors.Muted);
            caption.Location = new Point(0, 40);
            caption.Size = new Size(720, 28);
            intro.Controls.Add(heading);
            intro.Controls.Add(caption);
            _btnNewRegistration = MakeButton("new_registration", false, 170);
            _btnNewRegistration.Location = new Point(790, 0);
            _btnNewRegistration.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _btnNewRegistration.Click += (s, e) => _tabs.SelectedIndex = 1;
            intro.Controls.Add(_btnNewRegistration);
            layout.Controls.Add(intro, 0, 0);

            FlowLayoutPanel stats = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 10)
            };
            _lblOverviewStudents = AddStatCard(stats, "stat_students", "0", UiColors.Cyan);
            _lblOverviewCourses = AddStatCard(stats, "stat_courses", "0", UiColors.Blue);
            _lblOverviewEnrollments = AddStatCard(stats, "stat_active_enrollments", "0", UiColors.Green);
            _lblOverviewBalance = AddStatCard(stats, "stat_balance", "0 AFN", UiColors.Amber);
            _lblOverviewCollected = AddStatCard(stats, "stat_collected", "0 AFN", UiColors.Green);
            layout.Controls.Add(stats, 0, 1);

            GlassSurface recentCard = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(18) };
            TableLayoutPanel recentLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Color.Transparent };
            recentLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            recentLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            recentCard.Controls.Add(recentLayout);
            Label recentTitle = MakeLabel("recent_payments", 11f, true);
            recentLayout.Controls.Add(recentTitle, 0, 0);
            _gridRecentPayments = MakeGrid();
            recentLayout.Controls.Add(_gridRecentPayments, 0, 1);
            layout.Controls.Add(recentCard, 0, 2);
            return page;
        }

        private Label AddStatCard(FlowLayoutPanel host, string titleKey, string initialValue, Color accent)
        {
            GlassSurface card = new GlassSurface { Width = 190, Height = 104, CornerRadius = 14, Padding = new Padding(14, 10, 14, 8), Margin = new Padding(0, 0, 8, 0) };
            card.SurfaceColor = ColorTranslator.FromHtml("#112E50");
            Label title = MakeLabel(titleKey, 8.5f, false, UiColors.Muted);
            title.Dock = DockStyle.Top;
            title.Height = 27;
            Label value = new Label { Text = initialValue, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = accent, Font = new Font(_fontFamily, 15.5f, FontStyle.Bold), AutoEllipsis = true };
            card.Controls.Add(value);
            card.Controls.Add(title);
            host.Controls.Add(card);
            return value;
        }

        private TabPage BuildRegistrationsPage()
        {
            TabPage page = CreatePage();
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Color.Transparent };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 270));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            Panel heading = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Label title = MakeLabel("registrations_title", 14f, true);
            title.Dock = DockStyle.Right;
            title.Width = 470;
            heading.Controls.Add(title);
            _txtRegSearch = MakeSearchBox("search_registrations", 250);
            _txtRegSearch.Dock = DockStyle.Left;
            _txtRegSearch.TextChanged += (s, e) => RefreshEnrollments();
            heading.Controls.Add(_txtRegSearch);
            layout.Controls.Add(heading, 0, 0);

            GlassSurface form = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(12, 10, 12, 10) };
            FlowLayoutPanel fields = HorizontalFields();
            form.Controls.Add(fields);
            _cmbRegStudent = MakeCombo(190);
            _cmbRegCourse = MakeCombo(190);
            _cmbRegShift = MakeLocalizedCombo(150, new[] { "morning", "afternoon", "evening" }, new[] { "Morning", "Afternoon", "Evening" });
            _txtRegInstructor = MakeTextBox(false);
            _txtRegInstructor.Width = 180;
            _numRegFee = MakeMoneyInput(160);
            _cmbRegCurrency = MakeLocalizedCombo(105, new[] { "afn", "usd" }, new[] { "AFN", "USD" });
            _cmbRegStatus = MakeLocalizedCombo(135, new[] { "status_active", "status_paused", "status_completed", "status_cancelled" }, new[] { "Active", "Paused", "Completed", "Cancelled" });
            _dtpRegDate = MakeDatePicker(145);
            _txtRegNotes = MakeTextBox(false);
            _txtRegNotes.Width = 180;

            fields.Controls.Add(Field("field_student", _cmbRegStudent, 205));
            fields.Controls.Add(Field("field_course", _cmbRegCourse, 205));
            fields.Controls.Add(Field("field_shift", _cmbRegShift, 165));
            fields.Controls.Add(Field("field_instructor", _txtRegInstructor, 190));
            fields.Controls.Add(Field("field_fee", _numRegFee, 160));
            fields.Controls.Add(Field("field_currency", _cmbRegCurrency, 110));
            fields.Controls.Add(Field("field_status", _cmbRegStatus, 145));
            fields.Controls.Add(Field("field_enroll_date", _dtpRegDate, 155));
            fields.Controls.Add(Field("field_notes", _txtRegNotes, 190));

            _cmbRegCourse.SelectedIndexChanged += (s, e) => ApplySelectedCourseDefaults();
            _cmbRegCurrency.SelectedIndexChanged += (s, e) => { if (_ready) UpdateCurrencyRateHints(); };
            Panel actions = new Panel { Width = 225, Height = 78, Margin = new Padding(3, 2, 3, 2), BackColor = Color.Transparent };
            ActionButton save = MakeButton("save_registration", false, 205);
            save.Location = new Point(0, 21);
            save.Click += SaveRegistration_Click;
            actions.Controls.Add(save);
            fields.Controls.Add(actions);
            layout.Controls.Add(form, 0, 1);

            GlassSurface gridCard = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(12) };
            _gridEnrollments = MakeGrid();
            _gridEnrollments.CellDoubleClick += (s, e) => PrintSelectedRegistration();
            gridCard.Controls.Add(_gridEnrollments);
            layout.Controls.Add(gridCard, 0, 2);
            return page;
        }

        private TabPage BuildStudentsPage()
        {
            TabPage page = CreatePage();
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 365));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            GlassSurface form = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(14) };
            FlowLayoutPanel fields = VerticalFields();
            form.Controls.Add(fields);
            fields.Controls.Add(MakeLabel("student_form_title", 12f, true));
            _txtStudentName = MakeTextBox(false);
            _txtGuardian = MakeTextBox(false);
            _txtStudentPhone = MakeTextBox(false);
            _txtAlternatePhone = MakeTextBox(false);
            _txtEmail = MakeTextBox(false);
            _txtAddress = MakeTextBox(false);
            _txtStudentNotes = MakeTextBox(true);
            _txtStudentNotes.Height = 68;
            fields.Controls.Add(Field("field_full_name", _txtStudentName, 318));
            fields.Controls.Add(Field("field_guardian", _txtGuardian, 318));
            fields.Controls.Add(Field("field_phone", _txtStudentPhone, 318));
            fields.Controls.Add(Field("field_alternate_phone", _txtAlternatePhone, 318));
            fields.Controls.Add(Field("field_email", _txtEmail, 318));
            fields.Controls.Add(Field("field_address", _txtAddress, 318));
            fields.Controls.Add(Field("field_notes", _txtStudentNotes, 318, 96));
            FlowLayoutPanel actions = new FlowLayoutPanel { Width = 330, Height = 50, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Color.Transparent };
            _btnStudentSave = MakeButton("save_student", false, 112);
            _btnStudentSave.Margin = new Padding(2);
            _btnStudentSave.Click += SaveStudent_Click;
            _btnStudentClear = MakeButton("clear_form", true, 96);
            _btnStudentClear.Margin = new Padding(2);
            _btnStudentClear.Click += (s, e) => ClearStudentForm();
            _btnStudentArchive = MakeButton("archive_student", true, 108);
            _btnStudentArchive.Margin = new Padding(2);
            _btnStudentArchive.Enabled = false;
            _btnStudentArchive.Click += ArchiveStudent_Click;
            actions.Controls.Add(_btnStudentSave);
            actions.Controls.Add(_btnStudentClear);
            actions.Controls.Add(_btnStudentArchive);
            fields.Controls.Add(actions);
            layout.Controls.Add(form, 0, 0);

            GlassSurface gridCard = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(14) };
            TableLayoutPanel gridLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Panel gridTitle = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Label gridTitleLabel = MakeLabel("students_title", 12f, true);
            gridTitleLabel.Dock = DockStyle.Right;
            gridTitleLabel.Width = 240;
            gridTitle.Controls.Add(gridTitleLabel);
            _txtStudentSearch = MakeSearchBox("search_students", 260);
            _txtStudentSearch.Dock = DockStyle.Left;
            _txtStudentSearch.TextChanged += (s, e) => RefreshStudents();
            gridTitle.Controls.Add(_txtStudentSearch);
            gridLayout.Controls.Add(gridTitle, 0, 0);
            _gridStudents = MakeGrid();
            _gridStudents.CellClick += StudentsGrid_CellClick;
            gridLayout.Controls.Add(_gridStudents, 0, 1);
            gridCard.Controls.Add(gridLayout);
            layout.Controls.Add(gridCard, 1, 0);
            return page;
        }

        private TabPage BuildCoursesPage()
        {
            TabPage page = CreatePage();
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, RightToLeft = RightToLeft.Yes };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 365));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            GlassSurface form = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(14) };
            FlowLayoutPanel fields = VerticalFields();
            form.Controls.Add(fields);
            fields.Controls.Add(MakeLabel("course_form_title", 12f, true));
            _txtCourseCode = MakeTextBox(false);
            _txtCourseName = MakeTextBox(false);
            _numCourseWeeks = MakeNumeric(1, 520, 8, 318);
            _numCourseFee = MakeMoneyInput(210);
            _cmbCourseCurrency = MakeLocalizedCombo(100, new[] { "afn", "usd" }, new[] { "AFN", "USD" });
            _txtCourseDescription = MakeTextBox(true);
            _txtCourseDescription.Height = 84;
            fields.Controls.Add(Field("field_course_code", _txtCourseCode, 318));
            fields.Controls.Add(Field("field_course_name", _txtCourseName, 318));
            fields.Controls.Add(Field("field_duration_weeks", _numCourseWeeks, 318));
            fields.Controls.Add(Field("field_default_fee", _numCourseFee, 210));
            fields.Controls.Add(Field("field_currency", _cmbCourseCurrency, 120));
            fields.Controls.Add(Field("field_description", _txtCourseDescription, 318, 112));
            FlowLayoutPanel actions = new FlowLayoutPanel { Width = 330, Height = 50, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Color.Transparent };
            _btnCourseSave = MakeButton("save_course", false, 112);
            _btnCourseSave.Margin = new Padding(2);
            _btnCourseSave.Click += SaveCourse_Click;
            _btnCourseClear = MakeButton("clear_form", true, 96);
            _btnCourseClear.Margin = new Padding(2);
            _btnCourseClear.Click += (s, e) => ClearCourseForm();
            _btnCourseArchive = MakeButton("archive_course", true, 108);
            _btnCourseArchive.Margin = new Padding(2);
            _btnCourseArchive.Enabled = false;
            _btnCourseArchive.Click += ArchiveCourse_Click;
            actions.Controls.Add(_btnCourseSave);
            actions.Controls.Add(_btnCourseClear);
            actions.Controls.Add(_btnCourseArchive);
            fields.Controls.Add(actions);
            layout.Controls.Add(form, 0, 0);

            GlassSurface gridCard = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(14) };
            TableLayoutPanel gridLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            gridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Panel gridTitle = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Label gridTitleLabel = MakeLabel("courses_title", 12f, true);
            gridTitleLabel.Dock = DockStyle.Right;
            gridTitleLabel.Width = 240;
            gridTitle.Controls.Add(gridTitleLabel);
            _txtCourseSearch = MakeSearchBox("search_courses", 260);
            _txtCourseSearch.Dock = DockStyle.Left;
            _txtCourseSearch.TextChanged += (s, e) => RefreshCourses();
            gridTitle.Controls.Add(_txtCourseSearch);
            gridLayout.Controls.Add(gridTitle, 0, 0);
            _gridCourses = MakeGrid();
            _gridCourses.CellClick += CoursesGrid_CellClick;
            gridLayout.Controls.Add(_gridCourses, 0, 1);
            gridCard.Controls.Add(gridLayout);
            layout.Controls.Add(gridCard, 1, 0);
            return page;
        }

        private TabPage BuildPaymentsPage()
        {
            TabPage page = CreatePage();
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Color.Transparent };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            Panel heading = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Label title = MakeLabel("payments_title", 14f, true);
            title.Dock = DockStyle.Right;
            title.Width = 470;
            heading.Controls.Add(title);
            _txtPaySearch = MakeSearchBox("search_payments", 250);
            _txtPaySearch.Dock = DockStyle.Left;
            _txtPaySearch.TextChanged += (s, e) => RefreshPayments();
            heading.Controls.Add(_txtPaySearch);
            layout.Controls.Add(heading, 0, 0);

            GlassSurface form = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(12, 10, 12, 10) };
            FlowLayoutPanel fields = HorizontalFields();
            form.Controls.Add(fields);
            _cmbPayEnrollment = MakeCombo(290);
            _numPayAmount = MakeMoneyInput(170);
            _cmbPayCurrency = MakeLocalizedCombo(110, new[] { "afn", "usd" }, new[] { "AFN", "USD" });
            _numPayRate = MakeNumeric(0.000001m, 1000000m, _usdToAfn, 145, 4);
            _dtpPayDate = MakeDatePicker(155);
            _cmbPayMethod = MakeLocalizedCombo(145, new[] { "method_cash", "method_bank", "method_mobile" }, new[] { "Cash", "Bank", "Mobile" });
            _txtPayReference = MakeTextBox(false);
            _txtPayReference.Width = 170;
            _txtPayNotes = MakeTextBox(false);
            _txtPayNotes.Width = 170;
            fields.Controls.Add(Field("field_enrollment", _cmbPayEnrollment, 300));
            fields.Controls.Add(Field("field_payment_amount", _numPayAmount, 175));
            fields.Controls.Add(Field("field_currency", _cmbPayCurrency, 115));
            fields.Controls.Add(Field("field_exchange_rate", _numPayRate, 150));
            fields.Controls.Add(Field("field_payment_date", _dtpPayDate, 160));
            fields.Controls.Add(Field("field_payment_method", _cmbPayMethod, 150));
            fields.Controls.Add(Field("field_reference", _txtPayReference, 175));
            fields.Controls.Add(Field("field_notes", _txtPayNotes, 175));
            _cmbPayCurrency.SelectedIndexChanged += (s, e) => UpdatePaymentRate();
            Panel action = new Panel { Width = 190, Height = 75, Margin = new Padding(4), BackColor = Color.Transparent };
            ActionButton save = MakeButton("record_payment", false, 175);
            save.Location = new Point(0, 22);
            save.Click += SavePayment_Click;
            action.Controls.Add(save);
            fields.Controls.Add(action);
            layout.Controls.Add(form, 0, 1);

            GlassSurface gridCard = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(12) };
            _gridPayments = MakeGrid();
            gridCard.Controls.Add(_gridPayments);
            layout.Controls.Add(gridCard, 0, 2);
            return page;
        }

        private TabPage BuildReportsPage()
        {
            TabPage page = CreatePage();
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Color.Transparent };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            page.Controls.Add(layout);

            Panel intro = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Label title = MakeLabel("reports_title", 14f, true);
            title.Dock = DockStyle.Right;
            title.Width = 430;
            intro.Controls.Add(title);
            _txtReportSearch = MakeSearchBox("search_balances", 260);
            _txtReportSearch.Dock = DockStyle.Left;
            _txtReportSearch.TextChanged += (s, e) => RefreshOutstanding();
            intro.Controls.Add(_txtReportSearch);
            layout.Controls.Add(intro, 0, 0);

            FlowLayoutPanel exports = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent, WrapContents = false };
            _btnExportBalances = MakeButton("export_balances", false, 190);
            _btnExportBalances.Click += (s, e) => ExportGrid(_gridOutstanding, "outstanding-balances.csv");
            _btnExportPayments = MakeButton("export_payments", true, 190);
            _btnExportPayments.Click += (s, e) => ExportCurrentPayments();
            _btnPrintRegistration = MakeButton("print_selected", true, 190);
            _btnPrintRegistration.Click += (s, e) => PrintSelectedRegistration();
            exports.Controls.Add(_btnExportBalances);
            exports.Controls.Add(_btnExportPayments);
            exports.Controls.Add(_btnPrintRegistration);
            layout.Controls.Add(exports, 0, 1);

            GlassSurface gridCard = new GlassSurface { Dock = DockStyle.Fill, Padding = new Padding(12) };
            _gridOutstanding = MakeGrid();
            gridCard.Controls.Add(_gridOutstanding);
            layout.Controls.Add(gridCard, 0, 2);
            return page;
        }

        private TabPage BuildSettingsPage()
        {
            TabPage page = CreatePage();
            FlowLayoutPanel stack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.Transparent,
                Padding = new Padding(8)
            };
            page.Controls.Add(stack);

            GlassSurface preferences = new GlassSurface { Width = 700, Height = 330, Padding = new Padding(24), Margin = new Padding(0, 0, 0, 18) };
            FlowLayoutPanel fields = VerticalFields();
            fields.Width = 640;
            preferences.Controls.Add(fields);
            fields.Controls.Add(MakeLabel("settings_title", 14f, true));
            _cmbSettingsLanguage = MakeLocalizedCombo(280,
                new[] { "language_dari", "language_pashto", "language_english" },
                new[] { "fa-AF", "ps-AF", "en-US" });
            _cmbSettingsCurrency = MakeLocalizedCombo(280,
                new[] { "afn", "usd" }, new[] { "AFN", "USD" });
            _numUsdRate = MakeNumeric(0.0001m, 1000000m, 66.80m, 280, 4);
            fields.Controls.Add(Field("field_language", _cmbSettingsLanguage, 300));
            fields.Controls.Add(Field("field_display_currency", _cmbSettingsCurrency, 300));
            fields.Controls.Add(Field("field_usd_rate", _numUsdRate, 300));
            _lblSettingsRateNote = MakeLabel("settings_rate_note", 8.5f, false, UiColors.Muted);
            _lblSettingsRateNote.Width = 600;
            _lblSettingsRateNote.Height = 44;
            fields.Controls.Add(_lblSettingsRateNote);
            ActionButton save = MakeButton("save_settings", false, 190);
            save.Click += SaveSettings_Click;
            fields.Controls.Add(save);
            stack.Controls.Add(preferences);

            GlassSurface info = new GlassSurface { Width = 700, Height = 170, Padding = new Padding(24), Margin = new Padding(0, 0, 0, 18) };
            FlowLayoutPanel infoFields = VerticalFields();
            infoFields.Width = 640;
            info.Controls.Add(infoFields);
            infoFields.Controls.Add(MakeLabel("database_info_title", 12f, true));
            Label dbInfo = MakeLabel("database_info_text", 9f, false, UiColors.Muted);
            dbInfo.MaximumSize = new Size(620, 0);
            dbInfo.AutoSize = true;
            infoFields.Controls.Add(dbInfo);
            stack.Controls.Add(info);
            return page;
        }

        private FlowLayoutPanel HorizontalFields()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = true,
                AutoScroll = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0)
            };
        }

        private FlowLayoutPanel VerticalFields()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0)
            };
        }

        private Control Field(string key, Control input, int width, int height)
        {
            Panel wrapper = new Panel { Width = width, Height = height, Margin = new Padding(4, 2, 4, 2), BackColor = Color.Transparent };
            Label label = MakeLabel(key, 8.5f, false, UiColors.Muted);
            label.Location = new Point(0, 0);
            label.Size = new Size(width - 4, 23);
            input.Location = new Point(0, 26);
            input.Size = new Size(width - 4, Math.Max(30, height - 28));
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            wrapper.Controls.Add(label);
            wrapper.Controls.Add(input);
            return wrapper;
        }

        private Control Field(string key, Control input, int width)
        {
            return Field(key, input, width, 70);
        }

        private Label MakeLabel(string key, float size, bool bold, Color? color = null)
        {
            Label label = new Label
            {
                Text = T(key),
                Tag = key,
                AutoSize = true,
                ForeColor = color ?? UiColors.Text,
                Font = new Font(_fontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleRight,
                RightToLeft = RightToLeft.Yes,
                BackColor = Color.Transparent,
                Margin = new Padding(3, 3, 3, 3)
            };
            return label;
        }

        private TextBox MakeTextBox(bool multiline)
        {
            return new TextBox
            {
                Multiline = multiline,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = ColorTranslator.FromHtml("#0B2340"),
                ForeColor = UiColors.Text,
                Font = _normalFont,
                RightToLeft = RightToLeft.Yes,
                ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
                Margin = new Padding(3),
                Height = multiline ? 70 : 32
            };
        }

        private CueTextBox MakeSearchBox(string key, int width)
        {
            return new CueTextBox
            {
                Width = width,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = ColorTranslator.FromHtml("#0B2340"),
                ForeColor = UiColors.Text,
                Font = _normalFont,
                RightToLeft = RightToLeft.Yes,
                Height = 32,
                CueText = T(key),
                Tag = key,
                AccessibleName = T(key),
                Margin = new Padding(3)
            };
        }

        private ComboBox MakeCombo(int width)
        {
            return new ComboBox
            {
                Width = width,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = ColorTranslator.FromHtml("#0B2340"),
                ForeColor = UiColors.Text,
                Font = _normalFont,
                FlatStyle = FlatStyle.Flat,
                RightToLeft = RightToLeft.Yes,
                IntegralHeight = false,
                Height = 34
            };
        }

        private ComboBox MakeLocalizedCombo(int width, string[] keys, string[] values)
        {
            ComboBox combo = MakeCombo(width);
            combo.Tag = new ChoiceDefinition[] { };
            ChoiceDefinition[] definitions = new ChoiceDefinition[keys.Length];
            for (int i = 0; i < keys.Length; i++) definitions[i] = new ChoiceDefinition { Key = keys[i], Value = values[i] };
            combo.Tag = definitions;
            RefreshLocalizedCombo(combo, null);
            return combo;
        }

        private NumericUpDown MakeMoneyInput(int width)
        {
            return MakeNumeric(0m, 999999999m, 0m, width, 2);
        }

        private NumericUpDown MakeNumeric(decimal min, decimal max, decimal value, int width, int decimals = 0)
        {
            NumericUpDown input = new NumericUpDown
            {
                Width = width,
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, value)),
                DecimalPlaces = decimals,
                ThousandsSeparator = true,
                BackColor = ColorTranslator.FromHtml("#0B2340"),
                ForeColor = UiColors.Text,
                Font = _normalFont,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Right,
                RightToLeft = RightToLeft.Yes,
                Height = 32
            };
            return input;
        }

        private DateTimePicker MakeDatePicker(int width)
        {
            return new DateTimePicker
            {
                Width = width,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "yyyy/MM/dd",
                Font = _normalFont,
                CalendarForeColor = UiColors.Text,
                CalendarMonthBackground = UiColors.Surface,
                RightToLeft = RightToLeft.Yes,
                RightToLeftLayout = true,
                Height = 32
            };
        }

        private ActionButton MakeButton(string key, bool quiet, int width)
        {
            return new ActionButton
            {
                Text = T(key),
                Tag = key,
                Width = width,
                Height = 42,
                Quiet = quiet,
                ForeColor = UiColors.Text,
                Font = _boldFont,
                Margin = new Padding(4)
            };
        }

        private DataGridView MakeGrid()
        {
            DataGridView grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = ColorTranslator.FromHtml("#0B2340"),
                BorderStyle = BorderStyle.None,
                GridColor = ColorTranslator.FromHtml("#284665"),
                EnableHeadersVisualStyles = false,
                ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = ColorTranslator.FromHtml("#153A61"),
                    ForeColor = Color.White,
                    Font = _boldFont,
                    Alignment = DataGridViewContentAlignment.MiddleRight,
                    SelectionBackColor = ColorTranslator.FromHtml("#153A61"),
                    SelectionForeColor = Color.White,
                    Padding = new Padding(7, 0, 7, 0)
                },
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = ColorTranslator.FromHtml("#0E2948"),
                    ForeColor = UiColors.Text,
                    Font = _smallFont,
                    SelectionBackColor = ColorTranslator.FromHtml("#1C568B"),
                    SelectionForeColor = Color.White,
                    Alignment = DataGridViewContentAlignment.MiddleRight,
                    Padding = new Padding(7, 2, 7, 2)
                },
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = ColorTranslator.FromHtml("#112F50") },
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 42,
                RowTemplate = { Height = 38 },
                RightToLeft = RightToLeft.Yes
            };
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (grid.Rows.Count == 0)
                {
                    string empty = T("empty_state");
                    TextRenderer.DrawText(e.Graphics, empty, _normalFont, grid.ClientRectangle,
                        UiColors.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft);
                }
            };
            return grid;
        }

        private void Tabs_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _tabs.TabPages.Count) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Rectangle rect = e.Bounds;
            rect.Inflate(-4, -3);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (System.Drawing.Drawing2D.GraphicsPath path = GlassSurface.Rounded(rect, 10))
            using (System.Drawing.Drawing2D.LinearGradientBrush fill = new System.Drawing.Drawing2D.LinearGradientBrush(rect,
                selected ? UiColors.Blue : ColorTranslator.FromHtml("#102B49"),
                selected ? UiColors.Navy : ColorTranslator.FromHtml("#0B2340"), 0f))
            using (Pen border = new Pen(selected ? Color.FromArgb(145, UiColors.Cyan) : UiColors.Border, 1f))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
            string text = _tabs.TabPages[e.Index].Text;
            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (_language != "en-US") flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics, text, _boldFont, rect, selected ? Color.White : UiColors.Muted, flags);
        }

        private void LoadSettingsAndDatabase()
        {
            try
            {
                _db.EnsureDatabase();
                _language = _db.GetSetting("Language", "fa-AF");
                _displayCurrency = _db.GetSetting("DisplayCurrency", "AFN");
                decimal rate;
                if (decimal.TryParse(_db.GetSetting("UsdToAfn", "66.80"), NumberStyles.Any, CultureInfo.InvariantCulture, out rate) && rate > 0)
                    _usdToAfn = rate;
                SetDatabaseStatus(true, _db.LastStatusMessage);
            }
            catch (Exception ex)
            {
                SetDatabaseStatus(false, ex.Message);
                MessageBox.Show(T("database_connect_error") + Environment.NewLine + ex.Message,
                    T("database_error_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SetDatabaseStatus(bool connected, string detail)
        {
            if (_lblDatabase == null) return;
            _lblDatabase.Text = connected ? T("database_connected") : T("database_offline");
            _lblDatabase.ForeColor = connected ? UiColors.Green : UiColors.Amber;
            _lblDatabase.Tag = connected ? "database_connected" : "database_offline";
            _lblDatabase.AccessibleDescription = detail;
        }

        private void ReloadAll()
        {
            try
            {
                RefreshStudents();
                RefreshCourses();
                RefreshEnrollments();
                RefreshPayments();
                RefreshOutstanding();
                RefreshDropdowns();
                RefreshDashboard();
                UpdateHeader();
                if (_cmbSettingsLanguage != null) SelectChoice(_cmbSettingsLanguage, _language);
                if (_cmbSettingsCurrency != null) SelectChoice(_cmbSettingsCurrency, _displayCurrency);
                if (_numUsdRate != null) _numUsdRate.Value = Math.Max(_numUsdRate.Minimum, Math.Min(_numUsdRate.Maximum, _usdToAfn));
            }
            catch (Exception ex)
            {
                SetDatabaseStatus(false, ex.Message);
                ShowError(ex);
            }
        }

        private void RefreshCurrentPage()
        {
            if (_tabs.SelectedIndex == 0) RefreshDashboard();
            if (_tabs.SelectedIndex == 1) RefreshEnrollments();
            if (_tabs.SelectedIndex == 2) RefreshStudents();
            if (_tabs.SelectedIndex == 3) RefreshCourses();
            if (_tabs.SelectedIndex == 4) RefreshPayments();
            if (_tabs.SelectedIndex == 5) RefreshOutstanding();
        }

        private void UpdateHeader()
        {
            if (_lblHeaderDate != null)
            {
                _lblHeaderDate.Text = DateTime.Now.ToString("yyyy/MM/dd  |  HH:mm", CultureInfo.InvariantCulture);
                _lblHeaderDate.RightToLeft = RightToLeft.No;
            }
            UpdateCurrencyRateHints();
        }

        private void RefreshStudents()
        {
            if (_gridStudents == null) return;
            DataTable data = _db.GetStudents(_txtStudentSearch == null ? "" : _txtStudentSearch.Text.Trim());
            if (!data.Columns.Contains("IsActiveText")) data.Columns.Add("IsActiveText", typeof(string));
            foreach (DataRow row in data.Rows) row["IsActiveText"] = Convert.ToBoolean(row["IsActive"]) ? T("state_active") : T("state_archived");
            BindGrid(_gridStudents, data, new[]
            {
                Col("StudentId", "id", 0), Col("StudentCode", "student_code", 14), Col("FullName", "field_full_name", 25),
                Col("GuardianName", "field_guardian", 18), Col("Phone", "field_phone", 16), Col("IsActiveText", "state", 10)
            });
        }

        private void RefreshCourses()
        {
            if (_gridCourses == null) return;
            DataTable data = _db.GetCourses(_txtCourseSearch == null ? "" : _txtCourseSearch.Text.Trim());
            if (!data.Columns.Contains("IsActiveText")) data.Columns.Add("IsActiveText", typeof(string));
            if (!data.Columns.Contains("DefaultFeeDisplay")) data.Columns.Add("DefaultFeeDisplay", typeof(string));
            foreach (DataRow row in data.Rows)
            {
                row["IsActiveText"] = Convert.ToBoolean(row["IsActive"]) ? T("state_active") : T("state_archived");
                row["DefaultFeeDisplay"] = FormatAmount(Convert.ToDecimal(row["DefaultFee"]), Convert.ToString(row["DefaultCurrency"]));
            }
            BindGrid(_gridCourses, data, new[]
            {
                Col("CourseId", "id", 0), Col("CourseCode", "field_course_code", 15), Col("CourseName", "field_course_name", 30),
                Col("DurationWeeks", "field_duration_weeks", 12), Col("DefaultFeeDisplay", "field_default_fee", 17),
                Col("DefaultCurrency", "field_currency", 10), Col("IsActiveText", "state", 10)
            });
        }

        private void RefreshEnrollments()
        {
            if (_gridEnrollments == null) return;
            DataTable data = _db.GetEnrollments(_txtRegSearch == null ? "" : _txtRegSearch.Text.Trim());
            AddMoneyDisplayColumns(data, "FeeAmountAfn", "PaidAfn", "BalanceAfn");
            if (!data.Columns.Contains("ScheduleShiftDisplay")) data.Columns.Add("ScheduleShiftDisplay", typeof(string));
            foreach (DataRow row in data.Rows) row["ScheduleShiftDisplay"] = TranslateShift(Convert.ToString(row["ScheduleShift"]));
            BindGrid(_gridEnrollments, data, new[]
            {
                Col("EnrollmentId", "id", 0), Col("EnrollmentCode", "enrollment_code", 13), Col("FullName", "field_full_name", 21), Col("CourseName", "field_course_name", 22),
                Col("EnrollDate", "field_enroll_date", 12), Col("ScheduleShiftDisplay", "field_shift", 11), Col("FeeDisplay", "total_fee", 12), Col("PaidDisplay", "paid_total", 12),
                Col("BalanceDisplay", "remaining_balance", 12), Col("Status", "state", 10)
            });
            foreach (DataGridViewRow row in _gridEnrollments.Rows)
                row.Cells["Status"].Value = TranslateStatus(Convert.ToString(row.Cells["Status"].Value));
        }

        private void RefreshPayments()
        {
            if (_gridPayments == null) return;
            DataTable data = _db.GetPayments(_txtPaySearch == null ? "" : _txtPaySearch.Text.Trim(), 0);
            if (!data.Columns.Contains("AmountDisplay")) data.Columns.Add("AmountDisplay", typeof(string));
            if (!data.Columns.Contains("PaymentMethodDisplay")) data.Columns.Add("PaymentMethodDisplay", typeof(string));
            foreach (DataRow row in data.Rows)
            {
                row["AmountDisplay"] = FormatAmount(Convert.ToDecimal(row["Amount"]), Convert.ToString(row["CurrencyCode"]));
                row["PaymentMethodDisplay"] = TranslateMethod(Convert.ToString(row["PaymentMethod"]));
            }
            BindGrid(_gridPayments, data, new[]
            {
                Col("PaymentCode", "payment_code", 13), Col("PaymentDate", "field_payment_date", 15),
                Col("FullName", "field_full_name", 19), Col("CourseName", "field_course_name", 19),
                Col("AmountDisplay", "field_payment_amount", 15), Col("PaymentMethodDisplay", "field_payment_method", 11),
                Col("ReferenceNo", "field_reference", 12)
            });
        }

        private void RefreshOutstanding()
        {
            if (_gridOutstanding == null) return;
            DataTable data = _db.GetOutstandingReport(_txtReportSearch == null ? "" : _txtReportSearch.Text.Trim());
            AddMoneyDisplayColumns(data, "FeeAmountAfn", "PaidAfn", "BalanceAfn");
            BindGrid(_gridOutstanding, data, new[]
            {
                Col("EnrollmentId", "id", 0), Col("EnrollmentCode", "enrollment_code", 13), Col("FullName", "field_full_name", 19),
                Col("CourseName", "field_course_name", 19), Col("Phone", "field_phone", 13),
                Col("FeeDisplay", "total_fee", 13), Col("PaidDisplay", "paid_total", 13),
                Col("BalanceDisplay", "remaining_balance", 13), Col("EnrollDate", "field_enroll_date", 12)
            });
        }

        private void AddMoneyDisplayColumns(DataTable data, string feeColumn, string paidColumn, string balanceColumn)
        {
            if (!data.Columns.Contains("FeeDisplay")) data.Columns.Add("FeeDisplay", typeof(string));
            if (!data.Columns.Contains("PaidDisplay")) data.Columns.Add("PaidDisplay", typeof(string));
            if (!data.Columns.Contains("BalanceDisplay")) data.Columns.Add("BalanceDisplay", typeof(string));
            foreach (DataRow row in data.Rows)
            {
                row["FeeDisplay"] = FormatAfn(Convert.ToDecimal(row[feeColumn]));
                row["PaidDisplay"] = FormatAfn(Convert.ToDecimal(row[paidColumn]));
                row["BalanceDisplay"] = FormatAfn(Convert.ToDecimal(row[balanceColumn]));
            }
        }

        private void RefreshDropdowns()
        {
            if (_cmbRegStudent != null) BindCombo(_cmbRegStudent, _db.GetStudentChoices(), "StudentId", "DisplayName");
            if (_cmbRegCourse != null) BindCombo(_cmbRegCourse, _db.GetCourseChoices(), "CourseId", "DisplayName");
            if (_cmbPayEnrollment != null) BindCombo(_cmbPayEnrollment, _db.GetPaymentEnrollmentChoices(), "EnrollmentId", "DisplayName");
            UpdatePaymentRate();
        }

        private void RefreshDashboard()
        {
            if (_lblOverviewStudents == null) return;
            DashboardStats stats = _db.GetDashboardStats();
            _lblOverviewStudents.Text = stats.Students.ToString("N0", CultureInfo.InvariantCulture);
            _lblOverviewCourses.Text = stats.Courses.ToString("N0", CultureInfo.InvariantCulture);
            _lblOverviewEnrollments.Text = stats.ActiveEnrollments.ToString("N0", CultureInfo.InvariantCulture);
            _lblOverviewBalance.Text = FormatAfn(stats.OutstandingAfn);
            _lblOverviewCollected.Text = FormatAfn(stats.CollectedAfn);
            DataTable recent = _db.GetPayments("", 8);
            if (!recent.Columns.Contains("AmountDisplay")) recent.Columns.Add("AmountDisplay", typeof(string));
            foreach (DataRow row in recent.Rows) row["AmountDisplay"] = FormatAmount(Convert.ToDecimal(row["Amount"]), Convert.ToString(row["CurrencyCode"]));
            BindGrid(_gridRecentPayments, recent, new[]
            {
                Col("PaymentCode", "payment_code", 15), Col("PaymentDate", "field_payment_date", 20),
                Col("FullName", "field_full_name", 24), Col("CourseName", "field_course_name", 25),
                Col("AmountDisplay", "field_payment_amount", 16)
            });
        }

        private void BindGrid(DataGridView grid, DataTable data, GridColumn[] columns)
        {
            if (grid == null) return;
            grid.SuspendLayout();
            grid.DataSource = null;
            grid.Columns.Clear();
            grid.AutoGenerateColumns = false;
            foreach (GridColumn column in columns)
            {
                DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn
                {
                    Name = column.Name,
                    DataPropertyName = column.Name,
                    HeaderText = T(column.HeaderKey),
                    FillWeight = column.Weight,
                    MinimumWidth = column.Weight == 0 ? 2 : 62,
                    SortMode = DataGridViewColumnSortMode.Automatic,
                    Tag = column.HeaderKey,
                    ReadOnly = true
                };
                if (column.Weight == 0) col.Visible = false;
                grid.Columns.Add(col);
            }
            grid.DataSource = data;
            grid.ResumeLayout();
        }

        private static GridColumn Col(string name, string headerKey, float weight)
        {
            return new GridColumn { Name = name, HeaderKey = headerKey, Weight = weight };
        }

        private void BindCombo(ComboBox combo, DataTable data, string valueMember, string displayMember)
        {
            object selected = combo.SelectedValue;
            combo.DataSource = data;
            combo.ValueMember = valueMember;
            combo.DisplayMember = displayMember;
            combo.SelectedValue = selected;
            if (combo.SelectedIndex < 0 && combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private void ApplySelectedCourseDefaults()
        {
            if (_cmbRegCourse == null || _cmbRegCourse.SelectedItem == null) return;
            DataRowView row = _cmbRegCourse.SelectedItem as DataRowView;
            if (row == null) return;
            decimal fee = Convert.ToDecimal(row["DefaultFee"]);
            string currency = Convert.ToString(row["DefaultCurrency"]);
            _numRegFee.Value = Math.Max(_numRegFee.Minimum, Math.Min(_numRegFee.Maximum, fee));
            SelectChoice(_cmbRegCurrency, currency);
        }

        private void UpdatePaymentRate()
        {
            if (_numPayRate == null || _cmbPayCurrency == null) return;
            string currency = SelectedChoice(_cmbPayCurrency, "AFN");
            decimal rate = currency == "USD" ? _usdToAfn : 1m;
            _numPayRate.Value = Math.Max(_numPayRate.Minimum, Math.Min(_numPayRate.Maximum, rate));
            _numPayRate.Enabled = currency == "USD";
        }

        private void UpdateCurrencyRateHints()
        {
            if (_lblHeaderCurrency == null) return;
            _lblHeaderCurrency.Text = _displayCurrency + "   |   1 USD = " + _usdToAfn.ToString("N2", CultureInfo.InvariantCulture) + " AFN";
        }

        private string FormatAfn(decimal amountAfn)
        {
            decimal value = _displayCurrency == "USD" ? amountAfn / _usdToAfn : amountAfn;
            return value.ToString("N2", CultureInfo.InvariantCulture) + " " + _displayCurrency;
        }

        private static string FormatAmount(decimal amount, string currency)
        {
            return amount.ToString("N2", CultureInfo.InvariantCulture) + " " + currency;
        }

        private void SaveStudent_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtStudentName.Text) || string.IsNullOrWhiteSpace(_txtStudentPhone.Text))
            {
                MessageBox.Show(T("required_student_fields"), T("validation_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (string.IsNullOrWhiteSpace(_txtStudentName.Text)) _txtStudentName.Focus(); else _txtStudentPhone.Focus();
                return;
            }
            try
            {
                _editingStudentId = _db.SaveStudent(_editingStudentId, _txtStudentName.Text.Trim(), _txtGuardian.Text.Trim(),
                    _txtStudentPhone.Text.Trim(), _txtAlternatePhone.Text.Trim(), _txtEmail.Text.Trim(),
                    _txtAddress.Text.Trim(), _txtStudentNotes.Text.Trim());
                RefreshStudents();
                RefreshDropdowns();
                RefreshDashboard();
                ClearStudentForm();
                MessageBox.Show(T("student_saved"), T("done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void ArchiveStudent_Click(object sender, EventArgs e)
        {
            if (_editingStudentId <= 0) return;
            string question = T(_editingStudentActive ? "confirm_archive_student" : "confirm_reactivate_student");
            if (MessageBox.Show(question, T("confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                _db.SetStudentActive(_editingStudentId, !_editingStudentActive);
                RefreshStudents(); RefreshDropdowns(); RefreshDashboard(); ClearStudentForm();
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void StudentsGrid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow row = _gridStudents.Rows[e.RowIndex];
            _editingStudentId = Convert.ToInt32(row.Cells["StudentId"].Value);
            DataTable data = _db.GetStudents("");
            DataRow[] found = data.Select("StudentId=" + _editingStudentId.ToString(CultureInfo.InvariantCulture));
            if (found.Length == 0) return;
            DataRow r = found[0];
            _txtStudentName.Text = Convert.ToString(r["FullName"]);
            _txtGuardian.Text = Convert.ToString(r["GuardianName"]);
            _txtStudentPhone.Text = Convert.ToString(r["Phone"]);
            _txtAlternatePhone.Text = Convert.ToString(r["AlternatePhone"]);
            _txtEmail.Text = Convert.ToString(r["Email"]);
            _txtAddress.Text = Convert.ToString(r["Address"]);
            _txtStudentNotes.Text = Convert.ToString(r["Notes"]);
            _editingStudentActive = Convert.ToBoolean(r["IsActive"]);
            _btnStudentSave.Text = T("update_student");
            _btnStudentArchive.Text = T(_editingStudentActive ? "archive_student" : "reactivate_student");
            _btnStudentArchive.Enabled = true;
        }

        private void ClearStudentForm()
        {
            _editingStudentId = 0;
            _editingStudentActive = true;
            _txtStudentName.Clear(); _txtGuardian.Clear(); _txtStudentPhone.Clear(); _txtAlternatePhone.Clear();
            _txtEmail.Clear(); _txtAddress.Clear(); _txtStudentNotes.Clear();
            _btnStudentSave.Text = T("save_student");
            _btnStudentArchive.Text = T("archive_student");
            _btnStudentArchive.Enabled = false;
        }

        private void SaveCourse_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtCourseCode.Text) || string.IsNullOrWhiteSpace(_txtCourseName.Text))
            {
                MessageBox.Show(T("required_course_fields"), T("validation_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                _editingCourseId = _db.SaveCourse(_editingCourseId, _txtCourseCode.Text.Trim(), _txtCourseName.Text.Trim(),
                    Convert.ToInt32(_numCourseWeeks.Value), _numCourseFee.Value,
                    SelectedChoice(_cmbCourseCurrency, "AFN"), _txtCourseDescription.Text.Trim());
                RefreshCourses(); RefreshDropdowns(); RefreshDashboard(); ClearCourseForm();
                MessageBox.Show(T("course_saved"), T("done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void ArchiveCourse_Click(object sender, EventArgs e)
        {
            if (_editingCourseId <= 0) return;
            string question = T(_editingCourseActive ? "confirm_archive_course" : "confirm_reactivate_course");
            if (MessageBox.Show(question, T("confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                _db.SetCourseActive(_editingCourseId, !_editingCourseActive);
                RefreshCourses(); RefreshDropdowns(); RefreshDashboard(); ClearCourseForm();
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void CoursesGrid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            int id = Convert.ToInt32(_gridCourses.Rows[e.RowIndex].Cells["CourseId"].Value);
            DataRow[] found = _db.GetCourses("").Select("CourseId=" + id.ToString(CultureInfo.InvariantCulture));
            if (found.Length == 0) return;
            DataRow row = found[0];
            _editingCourseId = id;
            _txtCourseCode.Text = Convert.ToString(row["CourseCode"]);
            _txtCourseName.Text = Convert.ToString(row["CourseName"]);
            _numCourseWeeks.Value = Convert.ToDecimal(row["DurationWeeks"]);
            _numCourseFee.Value = Convert.ToDecimal(row["DefaultFee"]);
            SelectChoice(_cmbCourseCurrency, Convert.ToString(row["DefaultCurrency"]));
            _txtCourseDescription.Text = Convert.ToString(row["Description"]);
            _editingCourseActive = Convert.ToBoolean(row["IsActive"]);
            _btnCourseSave.Text = T("update_course");
            _btnCourseArchive.Text = T(_editingCourseActive ? "archive_course" : "reactivate_course");
            _btnCourseArchive.Enabled = true;
        }

        private void ClearCourseForm()
        {
            _editingCourseId = 0;
            _editingCourseActive = true;
            _txtCourseCode.Clear(); _txtCourseName.Clear(); _txtCourseDescription.Clear();
            _numCourseWeeks.Value = 8; _numCourseFee.Value = 0;
            SelectChoice(_cmbCourseCurrency, "AFN");
            _btnCourseSave.Text = T("save_course");
            _btnCourseArchive.Text = T("archive_course");
            _btnCourseArchive.Enabled = false;
        }

        private void SaveRegistration_Click(object sender, EventArgs e)
        {
            if (_cmbRegStudent.SelectedValue == null || _cmbRegCourse.SelectedValue == null)
            {
                MessageBox.Show(T("need_student_and_course"), T("validation_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string currency = SelectedChoice(_cmbRegCurrency, "AFN");
                decimal rate = currency == "USD" ? _usdToAfn : 1m;
                _db.CreateEnrollment(Convert.ToInt32(_cmbRegStudent.SelectedValue), Convert.ToInt32(_cmbRegCourse.SelectedValue),
                    SelectedChoice(_cmbRegShift, "Morning"), _txtRegInstructor.Text.Trim(), _dtpRegDate.Value,
                    _numRegFee.Value, currency, rate, SelectedChoice(_cmbRegStatus, "Active"), _txtRegNotes.Text.Trim());
                RefreshEnrollments(); RefreshDropdowns(); RefreshDashboard();
                _txtRegNotes.Clear(); _txtRegInstructor.Clear(); _numRegFee.Value = 0;
                MessageBox.Show(T("registration_saved"), T("done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void SavePayment_Click(object sender, EventArgs e)
        {
            if (_cmbPayEnrollment.SelectedValue == null)
            {
                MessageBox.Show(T("need_enrollment"), T("validation_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string currency = SelectedChoice(_cmbPayCurrency, "AFN");
                _db.AddPayment(Convert.ToInt32(_cmbPayEnrollment.SelectedValue), _numPayAmount.Value,
                    currency, _numPayRate.Value, _dtpPayDate.Value, SelectedChoice(_cmbPayMethod, "Cash"),
                    _txtPayReference.Text.Trim(), _txtPayNotes.Text.Trim());
                _numPayAmount.Value = 0; _txtPayReference.Clear(); _txtPayNotes.Clear();
                RefreshPayments(); RefreshDropdowns(); RefreshEnrollments(); RefreshOutstanding(); RefreshDashboard();
                MessageBox.Show(T("payment_saved"), T("done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void SaveSettings_Click(object sender, EventArgs e)
        {
            try
            {
                string language = SelectedChoice(_cmbSettingsLanguage, "fa-AF");
                string currency = SelectedChoice(_cmbSettingsCurrency, "AFN");
                decimal rate = _numUsdRate.Value;
                _db.SaveSettings(language, currency, rate);
                _language = language;
                _displayCurrency = currency;
                _usdToAfn = rate;
                ApplyLocalization();
                ReloadAll();
                MessageBox.Show(T("settings_saved"), T("done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void ExportCurrentPayments()
        {
            DataTable payments = _db.GetPayments(_txtPaySearch == null ? "" : _txtPaySearch.Text.Trim(), 0);
            ExportTable(payments, "payments.csv");
        }

        private void ExportGrid(DataGridView grid, string defaultName)
        {
            if (grid == null || grid.DataSource == null) return;
            DataTable table = grid.DataSource as DataTable;
            if (table != null) ExportTable(table, defaultName);
        }

        private void ExportTable(DataTable table, string defaultName)
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "CSV file (*.csv)|*.csv";
                dialog.FileName = defaultName;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    StringBuilder csv = new StringBuilder();
                    for (int c = 0; c < table.Columns.Count; c++)
                    {
                        if (c > 0) csv.Append(',');
                        csv.Append(Csv(table.Columns[c].ColumnName));
                    }
                    csv.AppendLine();
                    foreach (DataRow row in table.Rows)
                    {
                        for (int c = 0; c < table.Columns.Count; c++)
                        {
                            if (c > 0) csv.Append(',');
                            csv.Append(Csv(Convert.ToString(row[c], CultureInfo.InvariantCulture)));
                        }
                        csv.AppendLine();
                    }
                    File.WriteAllText(dialog.FileName, "\uFEFF" + csv.ToString(), new UTF8Encoding(true));
                    MessageBox.Show(T("export_completed"), T("done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { ShowError(ex); }
            }
        }

        private static string Csv(string value)
        {
            string text = value ?? "";
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        private void PrintSelectedRegistration()
        {
            DataGridView grid = _tabs.SelectedIndex == 1 ? _gridEnrollments : _gridOutstanding;
            if (grid == null || grid.CurrentRow == null || !grid.Columns.Contains("EnrollmentId"))
            {
                MessageBox.Show(T("select_registration_first"), T("print_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                int id = Convert.ToInt32(grid.CurrentRow.Cells["EnrollmentId"].Value);
                _printingData = _db.GetEnrollmentSlip(id);
                if (_printingData.Rows.Count == 0) throw new InvalidOperationException("Registration record was not found.");

                PrintDocument document = new PrintDocument();
                document.DocumentName = "Course registration slip";
                document.DefaultPageSettings.PaperSize = new PaperSize("A5", 583, 827);
                document.DefaultPageSettings.Margins = new Margins(42, 42, 45, 45);
                document.PrintPage += PrintRegistrationPage;
                using (PrintPreviewDialog preview = new PrintPreviewDialog())
                {
                    preview.Document = document;
                    preview.Width = 1000;
                    preview.Height = 760;
                    preview.ShowDialog(this);
                }
                document.Dispose();
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void PrintRegistrationPage(object sender, PrintPageEventArgs e)
        {
            if (_printingData == null || _printingData.Rows.Count == 0) return;
            DataRow row = _printingData.Rows[0];
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float x = e.MarginBounds.Left;
            float y = e.MarginBounds.Top;
            float width = e.MarginBounds.Width;
            using (Font title = new Font(_fontFamily, 15f, FontStyle.Bold))
            using (Font bold = new Font(_fontFamily, 10f, FontStyle.Bold))
            using (Font regular = new Font(_fontFamily, 9.5f, FontStyle.Regular))
            using (StringFormat rtl = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.DirectionRightToLeft })
            using (Pen line = new Pen(UiColors.Blue, 1.5f))
            {
                using (SolidBrush titleBrush = new SolidBrush(UiColors.Navy))
                    g.DrawString(T("app_title"), title, titleBrush, new RectangleF(x, y, width, 32), rtl);
                y += 43;
                g.DrawLine(line, x, y, x + width, y);
                y += 18;
                DrawSlipLine(g, T("enrollment_code") + ": " + Convert.ToString(row["EnrollmentCode"]), regular, x, ref y, width, rtl);
                DrawSlipLine(g, T("field_enroll_date") + ": " + Convert.ToDateTime(row["EnrollDate"]).ToString("yyyy/MM/dd"), regular, x, ref y, width, rtl);
                y += 8;
                DrawSlipLine(g, T("field_full_name") + ": " + Convert.ToString(row["FullName"]), bold, x, ref y, width, rtl);
                DrawSlipLine(g, T("field_phone") + ": " + Convert.ToString(row["Phone"]), regular, x, ref y, width, rtl);
                DrawSlipLine(g, T("field_course_name") + ": " + Convert.ToString(row["CourseName"]), regular, x, ref y, width, rtl);
                DrawSlipLine(g, T("field_shift") + ": " + TranslateShift(Convert.ToString(row["ScheduleShift"])), regular, x, ref y, width, rtl);
                DrawSlipLine(g, T("field_instructor") + ": " + Convert.ToString(row["InstructorName"]), regular, x, ref y, width, rtl);
                DrawSlipLine(g, T("field_status") + ": " + TranslateStatus(Convert.ToString(row["Status"])), regular, x, ref y, width, rtl);
                y += 10;
                DrawSlipLine(g, T("total_fee") + ": " + FormatAfn(Convert.ToDecimal(row["FeeAmountAfn"])), bold, x, ref y, width, rtl);
                DrawSlipLine(g, T("paid_total") + ": " + FormatAfn(Convert.ToDecimal(row["PaidAfn"])), bold, x, ref y, width, rtl);
                DrawSlipLine(g, T("remaining_balance") + ": " + FormatAfn(Convert.ToDecimal(row["BalanceAfn"])), bold, x, ref y, width, rtl);
                y += 20;
                g.DrawLine(Pens.LightGray, x, y, x + width, y);
                y += 18;
                g.DrawString(DateTime.Now.ToString("yyyy/MM/dd HH:mm"), regular, Brushes.Gray, new RectangleF(x, y, width, 22), rtl);
            }
            e.HasMorePages = false;
        }

        private static void DrawSlipLine(Graphics graphics, string text, Font font, float x, ref float y, float width, StringFormat format)
        {
            graphics.DrawString(text, font, Brushes.Black, new RectangleF(x, y, width, 25), format);
            y += 29;
        }

        private void ShowError(Exception ex)
        {
            MessageBox.Show(T("operation_error") + Environment.NewLine + ex.Message,
                T("error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void ApplyLocalization()
        {
            Text = T("app_title");
            bool rtl = _language != "en-US";
            RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
            RightToLeftLayout = rtl;
            LocalizeTree(this);
            ApplyDirection(this, rtl);
            foreach (TabPage page in _tabs.TabPages)
                page.Text = T(Convert.ToString(page.Tag));
            RefreshGridHeaders();
            if (_lblDatabase != null) _lblDatabase.Text = T(Convert.ToString(_lblDatabase.Tag));
            if (_lblSettingsRateNote != null) _lblSettingsRateNote.Text = T("settings_rate_note");
            if (_btnStudentSave != null) _btnStudentSave.Text = T(_editingStudentId > 0 ? "update_student" : "save_student");
            if (_btnCourseSave != null) _btnCourseSave.Text = T(_editingCourseId > 0 ? "update_course" : "save_course");
            if (_btnStudentArchive != null) _btnStudentArchive.Text = T(_editingStudentActive ? "archive_student" : "reactivate_student");
            if (_btnCourseArchive != null) _btnCourseArchive.Text = T(_editingCourseActive ? "archive_course" : "reactivate_course");
            UpdateCurrencyRateHints();
            if (_tabs != null) _tabs.Invalidate();
        }

        private void LocalizeTree(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                string key = control.Tag as string;
                CueTextBox cue = control as CueTextBox;
                if (cue != null)
                {
                    if (!string.IsNullOrEmpty(key))
                    {
                        cue.CueText = T(key);
                        cue.AccessibleName = T(key);
                    }
                }
                else if (!string.IsNullOrEmpty(key) && !(control is Button && (control == _btnStudentSave && _editingStudentId > 0 || control == _btnCourseSave && _editingCourseId > 0)))
                {
                    control.Text = T(key);
                }
                ComboBox combo = control as ComboBox;
                if (combo != null && combo.Tag is ChoiceDefinition[])
                    RefreshLocalizedCombo(combo, SelectedChoice(combo, null));
                LocalizeTree(control);
            }
        }

        private void ApplyDirection(Control parent, bool rtl)
        {
            foreach (Control control in parent.Controls)
            {
                control.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
                FlowLayoutPanel flow = control as FlowLayoutPanel;
                if (flow != null)
                    flow.FlowDirection = flow.FlowDirection == FlowDirection.TopDown
                        ? FlowDirection.TopDown : (rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);

                TableLayoutPanel table = control as TableLayoutPanel;
                if (table != null) table.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;

                TabControl tabs = control as TabControl;
                if (tabs != null)
                {
                    tabs.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
                    tabs.RightToLeftLayout = rtl;
                }

                DataGridView grid = control as DataGridView;
                if (grid != null)
                {
                    grid.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
                    foreach (DataGridViewColumn column in grid.Columns)
                        column.DefaultCellStyle.Alignment = rtl ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
                }

                Label label = control as Label;
                if (label != null && label.Tag is string)
                    label.TextAlign = rtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;

                TextBoxBase textBox = control as TextBoxBase;
                if (textBox != null) textBox.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
                NumericUpDown numeric = control as NumericUpDown;
                if (numeric != null) numeric.RightToLeft = RightToLeft.No;

                ComboBox combo = control as ComboBox;
                if (combo != null) combo.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;

                DateTimePicker date = control as DateTimePicker;
                if (date != null)
                {
                    date.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
                    date.RightToLeftLayout = rtl;
                }

                ApplyDirection(control, rtl);
            }
        }

        private void RefreshLocalizedCombo(ComboBox combo, string keepValue)
        {
            ChoiceDefinition[] definitions = combo.Tag as ChoiceDefinition[];
            if (definitions == null) return;
            combo.BeginUpdate();
            combo.DataSource = null;
            combo.Items.Clear();
            foreach (ChoiceDefinition definition in definitions)
                combo.Items.Add(new ChoiceItem { Key = definition.Key, Value = definition.Value, Text = T(definition.Key) });
            combo.DisplayMember = "Text";
            combo.ValueMember = "Value";
            combo.EndUpdate();
            if (!string.IsNullOrEmpty(keepValue)) SelectChoice(combo, keepValue);
            if (combo.SelectedIndex < 0 && combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private void RefreshGridHeaders()
        {
            foreach (DataGridView grid in new[] { _gridRecentPayments, _gridStudents, _gridCourses, _gridEnrollments, _gridPayments, _gridOutstanding })
            {
                if (grid == null) continue;
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    string key = column.Tag as string;
                    if (!string.IsNullOrEmpty(key)) column.HeaderText = T(key);
                }
            }
        }

        private string TranslateStatus(string status)
        {
            if (status == "Active") return T("status_active");
            if (status == "Paused") return T("status_paused");
            if (status == "Completed") return T("status_completed");
            if (status == "Cancelled") return T("status_cancelled");
            return status;
        }

        private string SelectedChoice(ComboBox combo, string fallback)
        {
            if (combo == null || combo.SelectedItem == null) return fallback;
            ChoiceItem choice = combo.SelectedItem as ChoiceItem;
            if (choice != null) return choice.Value;
            object value = combo.SelectedValue;
            return value == null || value == DBNull.Value ? fallback : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private void SelectChoice(ComboBox combo, string value)
        {
            if (combo == null) return;
            for (int i = 0; i < combo.Items.Count; i++)
            {
                ChoiceItem item = combo.Items[i] as ChoiceItem;
                if (item != null && string.Equals(item.Value, value, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }
            if (combo.DataSource != null)
            {
                try { combo.SelectedValue = Convert.ChangeType(value, combo.ValueMember == "CourseId" || combo.ValueMember == "StudentId" ? typeof(int) : typeof(string)); }
                catch { }
            }
        }

        private string TranslateShift(string value)
        {
            if (value == "Morning") return T("morning");
            if (value == "Afternoon") return T("afternoon");
            if (value == "Evening") return T("evening");
            return value;
        }

        private string TranslateMethod(string value)
        {
            if (value == "Cash") return T("method_cash");
            if (value == "Bank") return T("method_bank");
            if (value == "Mobile") return T("method_mobile");
            if (value == "Legacy import") return T("method_legacy");
            return value;
        }

        private string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            Dictionary<string, string> language;
            string value;
            if (_translations.TryGetValue(_language, out language) && language.TryGetValue(key, out value)) return value;
            if (_translations.TryGetValue("fa-AF", out language) && language.TryGetValue(key, out value)) return value;
            return key;
        }

        private sealed class GridColumn
        {
            public string Name;
            public string HeaderKey;
            public float Weight;
        }

        private sealed class ChoiceDefinition
        {
            public string Key;
            public string Value;
        }

        private sealed class ChoiceItem
        {
            public string Key;
            public string Value;
            public string Text;
            public override string ToString() { return Text; }
        }

        private static Dictionary<string, Dictionary<string, string>> BuildTranslations()
        {
            Dictionary<string, string> fa = new Dictionary<string, string>
            {
                {"app_title","مدیریت ثبت‌نام کورس‌ها"}, {"app_subtitle","سیستم شاگردان، کورس‌ها و حساب فیس"},
                {"nav_overview","نمای کلی"}, {"nav_registrations","ثبت‌نام‌ها"}, {"nav_students","شاگردان"}, {"nav_courses","کورس‌ها"}, {"nav_payments","واریزی‌ها"}, {"nav_reports","گزارش‌ها"}, {"nav_settings","تنظیمات"},
                {"overview_title","نمای کلی اداره"}, {"overview_caption","خلاصه وضعیت ثبت‌نام‌ها و حساب فیس"}, {"recent_payments","واریزی‌های تازه"},
                {"stat_students","شاگردان فعال"}, {"stat_courses","کورس‌های فعال"}, {"stat_active_enrollments","ثبت‌نام‌های فعال"}, {"stat_balance","باقی‌داری فیس"}, {"stat_collected","مجموع واریزی"},
                {"new_registration","ثبت‌نام نو"}, {"clear_form","پاک‌کردن"}, {"reactivate_student","فعال‌سازی دوباره"}, {"reactivate_course","فعال‌سازی دوباره"}, {"registrations_title","ثبت‌نام شاگرد در کورس"}, {"students_title","فهرست شاگردان"}, {"courses_title","فهرست کورس‌ها"}, {"payments_title","ثبت واریزی فیس"}, {"reports_title","گزارش حساب و باقی‌داری"},
                {"student_form_title","مشخصات شاگرد"}, {"course_form_title","مشخصات کورس"}, {"save_student","ثبت شاگرد"}, {"update_student","ذخیره تغییرات"}, {"archive_student","غیرفعال‌سازی"},
                {"save_course","ثبت کورس"}, {"update_course","ذخیره تغییرات"}, {"archive_course","غیرفعال‌سازی"}, {"save_registration","ثبت‌نام شاگرد"}, {"record_payment","ثبت واریزی"},
                {"field_student","شاگرد"}, {"field_course","کورس"}, {"field_shift","نوبت درسی"}, {"field_instructor","نام آموزگار"}, {"field_fee","فیس کورس"}, {"field_currency","واحد پول"}, {"field_status","وضعیت"}, {"field_enroll_date","تاریخ ثبت‌نام"}, {"field_notes","یادداشت"},
                {"field_full_name","نام مکمل شاگرد"}, {"field_guardian","نام پدر یا سرپرست"}, {"field_phone","شماره تماس"}, {"field_alternate_phone","شماره تماس دوم"}, {"field_email","ایمیل"}, {"field_address","آدرس"},
                {"field_course_code","کود کورس"}, {"field_course_name","نام کورس"}, {"field_duration_weeks","مدت کورس (هفته)"}, {"field_default_fee","فیس پیش‌فرض"}, {"field_description","توضیحات کورس"},
                {"field_enrollment","ثبت‌نام مربوط"}, {"field_payment_amount","مبلغ واریزی"}, {"field_exchange_rate","نرخ دالر به افغانی"}, {"field_payment_date","تاریخ واریزی"}, {"field_payment_method","روش پرداخت"}, {"field_reference","شماره رسید / حواله"},
                {"total_fee","فیس مجموعی"}, {"paid_total","مجموع واریزی"}, {"remaining_balance","باقی‌داری"}, {"enrollment_code","شماره ثبت‌نام"}, {"payment_code","شماره واریزی"}, {"student_code","کود شاگرد"}, {"id","شناسه"}, {"state","حالت"}, {"state_active","فعال"}, {"state_archived","غیرفعال"},
                {"status_active","فعال"}, {"status_paused","متوقف"}, {"status_completed","تکمیل‌شده"}, {"status_cancelled","لغوشده"}, {"morning","صبح"}, {"afternoon","بعد از چاشت"}, {"evening","شام"}, {"method_cash","نقدی"}, {"method_bank","بانکی"}, {"method_mobile","پول موبایلی"}, {"method_legacy","انتقال از نسخه قبلی"},
                {"language_dari","دری"}, {"language_pashto","پښتو"}, {"language_english","English"}, {"afn","افغانی (AFN)"}, {"usd","دالر (USD)"},
                {"settings_title","تنظیمات عمومی"}, {"field_language","زبان برنامه"}, {"field_display_currency","واحد پول نمایشی"}, {"field_usd_rate","نرخ یک دالر به افغانی"}, {"settings_rate_note","نرخ این‌جا برای تبدیل رقم‌های نمایشی استفاده می‌شود. نرخ جداگانهٔ هر ثبت‌نام و واریزی در دیتابیس محفوظ می‌ماند."}, {"save_settings","ذخیره تنظیمات"}, {"database_info_title","درباره دیتابیس"}, {"database_info_text","اطلاعات شاگرد، کورس، ثبت‌نام و واریزی در جدول‌های جداگانه ذخیره می‌شود. واریزی‌های ثبت‌شده حذف نمی‌شوند و نرخ تبدیل هر پرداخت محفوظ می‌ماند."},
                {"export_balances","گرفتن گزارش باقی‌داری"}, {"export_payments","گرفتن گزارش واریزی‌ها"}, {"print_selected","نمایش برگه ثبت‌نام"}, {"field_phone_short","تماس"},
                {"database_connected","دیتابیس وصل است"}, {"database_offline","دیتابیس وصل نیست"}, {"database_connect_error","برنامه به SQL Server وصل نشد. سرویس SQL Server یا LocalDB را بررسی کنید."}, {"database_error_title","مشکل اتصال دیتابیس"},
                {"required_student_fields","نام شاگرد و شماره تماس را خانه‌پری کنید."}, {"required_course_fields","کود کورس و نام کورس را خانه‌پری کنید."}, {"need_student_and_course","برای ثبت‌نام، شاگرد و کورس را انتخاب کنید."}, {"need_enrollment","یک ثبت‌نام را برای واریزی انتخاب کنید."},
                {"validation_title","بررسی معلومات"}, {"confirm_title","تأیید"}, {"confirm_archive_student","شاگرد انتخاب‌شده غیرفعال شود؟ سوابق قبلی باقی می‌ماند."}, {"confirm_archive_course","کورس انتخاب‌شده غیرفعال شود؟ ثبت‌نام‌های قبلی باقی می‌ماند."}, {"confirm_reactivate_student","شاگرد دوباره فعال شود؟"}, {"confirm_reactivate_course","کورس دوباره فعال شود؟"},
                {"student_saved","معلومات شاگرد ذخیره شد."}, {"course_saved","معلومات کورس ذخیره شد."}, {"registration_saved","ثبت‌نام با موفقیت ذخیره شد."}, {"payment_saved","واریزی ثبت شد."}, {"settings_saved","تنظیمات ذخیره شد."}, {"done_title","انجام شد"}, {"error_title","خطا"}, {"operation_error","در اجرای این کار مشکل پیش آمد:"},
                {"export_completed","گزارش به شکل CSV ذخیره شد."}, {"select_registration_first","نخست یک ثبت‌نام را انتخاب کنید."}, {"print_title","برگه ثبت‌نام"}, {"print_available_from_registrations","برای چاپ، ثبت‌نام را از تب ثبت‌نام‌ها انتخاب کنید."}, {"print_feature_note","شناسه ثبت‌نام انتخاب‌شده:"},
                {"search_registrations","جستجو در ثبت‌نام‌ها..."}, {"search_students","جستجوی نام یا شماره تماس..."}, {"search_courses","جستجوی نام یا کود کورس..."}, {"search_payments","جستجوی واریزی‌ها..."}, {"search_balances","جستجو در باقی‌داری‌ها..."}, {"empty_state","فعلاً هیچ موردی ثبت نشده است."}
            };

            Dictionary<string, string> ps = new Dictionary<string, string>
            {
                {"app_title","د کورسونو د نوم‌لیکنې مدیریت"}, {"app_subtitle","د زده‌کوونکو، کورسونو او فیس حساب"},
                {"nav_overview","لنډه کتنه"}, {"nav_registrations","نوم‌لیکنې"}, {"nav_students","زده‌کوونکي"}, {"nav_courses","کورسونه"}, {"nav_payments","تادیې"}, {"nav_reports","راپورونه"}, {"nav_settings","امستنې"},
                {"overview_title","د ادارې لنډه کتنه"}, {"overview_caption","د نوم‌لیکنو او فیس د حساب لنډیز"}, {"recent_payments","وروستۍ تادیې"},
                {"stat_students","فعال زده‌کوونکي"}, {"stat_courses","فعال کورسونه"}, {"stat_active_enrollments","فعالې نوم‌لیکنې"}, {"stat_balance","پاتې فیس"}, {"stat_collected","ټولې تادیې"},
                {"new_registration","نوې نوم‌لیکنه"}, {"clear_form","پاکول"}, {"reactivate_student","بیا فعالول"}, {"reactivate_course","بیا فعالول"}, {"registrations_title","په کورس کې د زده‌کوونکي نوم‌لیکنه"}, {"students_title","د زده‌کوونکو لړلیک"}, {"courses_title","د کورسونو لړلیک"}, {"payments_title","د فیس تادیه ثبتول"}, {"reports_title","د حساب او پاتې فیس راپور"},
                {"student_form_title","د زده‌کوونکي معلومات"}, {"course_form_title","د کورس معلومات"}, {"save_student","زده‌کوونکی ثبتول"}, {"update_student","بدلونونه ساتل"}, {"archive_student","غیرفعالول"},
                {"save_course","کورس ثبتول"}, {"update_course","بدلونونه ساتل"}, {"archive_course","غیرفعالول"}, {"save_registration","نوم‌لیکنه ثبتول"}, {"record_payment","تادیه ثبتول"},
                {"field_student","زده‌کوونکی"}, {"field_course","کورس"}, {"field_shift","د درس وخت"}, {"field_instructor","د ښوونکي نوم"}, {"field_fee","د کورس فیس"}, {"field_currency","پولي واحد"}, {"field_status","حالت"}, {"field_enroll_date","د نوم‌لیکنې نېټه"}, {"field_notes","یادښت"},
                {"field_full_name","د زده‌کوونکي بشپړ نوم"}, {"field_guardian","د پلار یا سرپرست نوم"}, {"field_phone","د اړیکې شمېره"}, {"field_phone_short","تماس"}, {"field_alternate_phone","دویمه د اړیکې شمېره"}, {"field_email","برېښنالیک"}, {"field_address","پته"},
                {"field_course_code","د کورس کوډ"}, {"field_course_name","د کورس نوم"}, {"field_duration_weeks","د کورس موده (اونۍ)"}, {"field_default_fee","اصلي فیس"}, {"field_description","د کورس معلومات"},
                {"field_enrollment","اړونده نوم‌لیکنه"}, {"field_payment_amount","د تادیې اندازه"}, {"field_exchange_rate","د ډالر او افغانۍ نرخ"}, {"field_payment_date","د تادیې نېټه"}, {"field_payment_method","د تادیې لاره"}, {"field_reference","د رسید / حوالې شمېره"},
                {"total_fee","ټول فیس"}, {"paid_total","ټولې تادیې"}, {"remaining_balance","پاتې حساب"}, {"enrollment_code","د نوم‌لیکنې شمېره"}, {"payment_code","د تادیې شمېره"}, {"student_code","د زده‌کوونکي کوډ"}, {"id","پېژند"}, {"state","حالت"}, {"state_active","فعال"}, {"state_archived","غیرفعال"},
                {"status_active","فعال"}, {"status_paused","ځنډول شوی"}, {"status_completed","بشپړ شوی"}, {"status_cancelled","لغوه شوی"}, {"morning","سهار"}, {"afternoon","ماسپښین"}, {"evening","ماښام"}, {"method_cash","نغدې"}, {"method_bank","بانکي"}, {"method_mobile","موبایلي پیسې"}, {"method_legacy","له پخوانۍ نسخې څخه"},
                {"language_dari","دري"}, {"language_pashto","پښتو"}, {"language_english","English"}, {"afn","افغانۍ (AFN)"}, {"usd","ډالر (USD)"},
                {"settings_title","عمومي امستنې"}, {"field_language","د پروګرام ژبه"}, {"field_display_currency","د ښودلو پولي واحد"}, {"field_usd_rate","د یو ډالر نرخ په افغانۍ"}, {"settings_rate_note","دا نرخ یوازې د ښودل شویو شمېرو د بدلون لپاره کارېږي. د هرې نوم‌لیکنې او تادیې خپل د تبادلې نرخ په ډیټابېس کې ساتل کېږي."}, {"save_settings","امستنې ساتل"}, {"database_info_title","د ډیټابېس په اړه"}, {"database_info_text","د زده‌کوونکو، کورسونو، نوم‌لیکنو او تادیو معلومات په جلا جدولونو کې ساتل کېږي. ثبت شوې تادیې نه حذف کېږي او د هرې تادیې د تبادلې نرخ خوندي پاتې کېږي."},
                {"export_balances","د پاتې حساب راپور"}, {"export_payments","د تادیو راپور"}, {"print_selected","د نوم‌لیکنې پاڼه"},
                {"database_connected","ډیټابېس وصل دی"}, {"database_offline","ډیټابېس وصل نه دی"}, {"database_connect_error","پروګرام SQL Server ته وصل نه شو. د SQL Server یا LocalDB خدمت وګورئ."}, {"database_error_title","د ډیټابېس د اړیکې ستونزه"},
                {"required_student_fields","د زده‌کوونکي نوم او د اړیکې شمېره ولیکئ."}, {"required_course_fields","د کورس کوډ او نوم ولیکئ."}, {"need_student_and_course","د نوم‌لیکنې لپاره زده‌کوونکی او کورس وټاکئ."}, {"need_enrollment","د تادیې لپاره یوه نوم‌لیکنه وټاکئ."},
                {"validation_title","د معلوماتو کتنه"}, {"confirm_title","تایید"}, {"confirm_archive_student","ټاکل شوی زده‌کوونکی غیرفعال شي؟ پخواني معلومات به پاتې وي."}, {"confirm_archive_course","ټاکل شوی کورس غیرفعال شي؟ پخوانۍ نوم‌لیکنې به پاتې وي."}, {"confirm_reactivate_student","زده‌کوونکی بېرته فعال شي؟"}, {"confirm_reactivate_course","کورس بېرته فعال شي؟"},
                {"student_saved","د زده‌کوونکي معلومات خوندي شول."}, {"course_saved","د کورس معلومات خوندي شول."}, {"registration_saved","نوم‌لیکنه په بریالیتوب ثبت شوه."}, {"payment_saved","تادیه ثبت شوه."}, {"settings_saved","امستنې خوندي شوې."}, {"done_title","بشپړ شو"}, {"error_title","تېروتنه"}, {"operation_error","د دې کار پر مهال ستونزه رامنځته شوه:"},
                {"export_completed","راپور د CSV په بڼه خوندي شو."}, {"select_registration_first","لومړی یوه نوم‌لیکنه وټاکئ."}, {"print_title","د نوم‌لیکنې پاڼه"}, {"print_available_from_registrations","د چاپ لپاره د نوم‌لیکنو له برخې یوه نوم‌لیکنه وټاکئ."}, {"print_feature_note","د ټاکل شوې نوم‌لیکنې پېژند:"},
                {"search_registrations","په نوم‌لیکنو کې لټون..."}, {"search_students","د نوم یا اړیکې شمېره ولټوئ..."}, {"search_courses","د کورس نوم یا کوډ ولټوئ..."}, {"search_payments","په تادیو کې لټون..."}, {"search_balances","په پاتې حسابونو کې لټون..."}, {"empty_state","تر اوسه کوم معلومات نه دي ثبت شوي."}
            };

            Dictionary<string, string> en = new Dictionary<string, string>
            {
                {"app_title","Course Registration Manager"}, {"app_subtitle","Students, courses and tuition accounts"},
                {"nav_overview","Overview"}, {"nav_registrations","Registrations"}, {"nav_students","Students"}, {"nav_courses","Courses"}, {"nav_payments","Payments"}, {"nav_reports","Reports"}, {"nav_settings","Settings"},
                {"overview_title","Administration overview"}, {"overview_caption","A clear summary of registrations and tuition accounts"}, {"recent_payments","Recent payments"},
                {"stat_students","Active students"}, {"stat_courses","Active courses"}, {"stat_active_enrollments","Active registrations"}, {"stat_balance","Outstanding balance"}, {"stat_collected","Total collected"},
                {"new_registration","New registration"}, {"clear_form","Clear"}, {"reactivate_student","Reactivate"}, {"reactivate_course","Reactivate"}, {"registrations_title","Register a student in a course"}, {"students_title","Student directory"}, {"courses_title","Course directory"}, {"payments_title","Record a tuition payment"}, {"reports_title","Balance and payment reports"},
                {"student_form_title","Student details"}, {"course_form_title","Course details"}, {"save_student","Save student"}, {"update_student","Save changes"}, {"archive_student","Archive student"},
                {"save_course","Save course"}, {"update_course","Save changes"}, {"archive_course","Archive course"}, {"save_registration","Create registration"}, {"record_payment","Record payment"},
                {"field_student","Student"}, {"field_course","Course"}, {"field_shift","Class shift"}, {"field_instructor","Instructor"}, {"field_fee","Course fee"}, {"field_currency","Currency"}, {"field_status","Status"}, {"field_enroll_date","Registration date"}, {"field_notes","Notes"},
                {"field_full_name","Student full name"}, {"field_guardian","Parent or guardian"}, {"field_phone","Phone number"}, {"field_phone_short","Phone"}, {"field_alternate_phone","Alternate phone"}, {"field_email","Email"}, {"field_address","Address"},
                {"field_course_code","Course code"}, {"field_course_name","Course name"}, {"field_duration_weeks","Duration (weeks)"}, {"field_default_fee","Default fee"}, {"field_description","Course description"},
                {"field_enrollment","Registration"}, {"field_payment_amount","Payment amount"}, {"field_exchange_rate","USD to AFN rate"}, {"field_payment_date","Payment date"}, {"field_payment_method","Payment method"}, {"field_reference","Receipt / reference"},
                {"total_fee","Total fee"}, {"paid_total","Paid"}, {"remaining_balance","Remaining"}, {"enrollment_code","Registration ID"}, {"payment_code","Payment ID"}, {"student_code","Student ID"}, {"id","ID"}, {"state","State"}, {"state_active","Active"}, {"state_archived","Archived"},
                {"status_active","Active"}, {"status_paused","Paused"}, {"status_completed","Completed"}, {"status_cancelled","Cancelled"}, {"morning","Morning"}, {"afternoon","Afternoon"}, {"evening","Evening"}, {"method_cash","Cash"}, {"method_bank","Bank"}, {"method_mobile","Mobile money"}, {"method_legacy","Legacy import"},
                {"language_dari","Dari"}, {"language_pashto","Pashto"}, {"language_english","English"}, {"afn","Afghani (AFN)"}, {"usd","US Dollar (USD)"},
                {"settings_title","General settings"}, {"field_language","Application language"}, {"field_display_currency","Display currency"}, {"field_usd_rate","One USD in AFN"}, {"settings_rate_note","This rate converts displayed totals only. The exchange rate used for each registration and payment is saved with that record."}, {"save_settings","Save settings"}, {"database_info_title","Database information"}, {"database_info_text","Student, course, registration and payment data are stored in separate tables. Recorded payments are not deleted, and each payment keeps its original exchange rate."},
                {"export_balances","Export balance report"}, {"export_payments","Export payments"}, {"print_selected","Registration slip"},
                {"database_connected","Database connected"}, {"database_offline","Database unavailable"}, {"database_connect_error","The application could not connect to SQL Server. Check SQL Server or LocalDB."}, {"database_error_title","Database connection issue"},
                {"required_student_fields","Enter the student's name and phone number."}, {"required_course_fields","Enter the course code and course name."}, {"need_student_and_course","Select a student and a course to create a registration."}, {"need_enrollment","Select a registration before recording a payment."},
                {"validation_title","Check information"}, {"confirm_title","Confirm"}, {"confirm_archive_student","Archive this student? Previous records will remain available."}, {"confirm_archive_course","Archive this course? Existing registrations will remain available."}, {"confirm_reactivate_student","Reactivate this student?"}, {"confirm_reactivate_course","Reactivate this course?"},
                {"student_saved","Student details saved."}, {"course_saved","Course details saved."}, {"registration_saved","Registration saved successfully."}, {"payment_saved","Payment recorded."}, {"settings_saved","Settings saved."}, {"done_title","Done"}, {"error_title","Error"}, {"operation_error","The operation could not be completed:"},
                {"export_completed","The report was saved as a CSV file."}, {"select_registration_first","Select a registration first."}, {"print_title","Registration slip"}, {"print_available_from_registrations","Select a registration from the Registrations tab first."}, {"print_feature_note","Selected registration ID:"},
                {"search_registrations","Search registrations..."}, {"search_students","Search name or phone..."}, {"search_courses","Search course name or code..."}, {"search_payments","Search payments..."}, {"search_balances","Search outstanding balances..."}, {"empty_state","No records have been added yet."}
            };

            return new Dictionary<string, Dictionary<string, string>>
            {
                {"fa-AF", fa}, {"ps-AF", ps}, {"en-US", en}
            };
        }
    }
}
