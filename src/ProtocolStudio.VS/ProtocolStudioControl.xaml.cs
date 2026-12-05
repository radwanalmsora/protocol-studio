using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.Win32;
using ProtocolStudio.Core;
using DTE2 = EnvDTE80.DTE2;

namespace ProtocolStudio.VS
{
    internal sealed class DiagnosticRow
    {
        public DiagnosticRow(Diagnostic diagnostic)
        {
            Line = diagnostic.Line;
            string where = diagnostic.Line > 0 ? "line " + diagnostic.Line.ToString().PadLeft(3) : "         ";
            Text = where + "  " + diagnostic.Severity.ToString().ToUpperInvariant().PadRight(7) + " " + diagnostic.Message;
        }

        public int Line { get; private set; }
        public string Text { get; private set; }

        public override string ToString()
        {
            return Text;
        }
    }

    internal sealed class FieldRow
    {
        public string Offset { get; set; }
        public string Bits { get; set; }
        public string Name { get; set; }
        public string Type { get; set; }
        public string Details { get; set; }
    }

    /// <summary>The Protocol Studio tool window: definition editor, bit map, packet analyzer and code generation.</summary>
    public partial class ProtocolStudioControl : UserControl
    {
        private const int MaxBitMapRows = 128;

        private static readonly Color[] Palette =
        {
            Color.FromArgb(0xA0, 0x4F, 0x9D, 0xE0),
            Color.FromArgb(0xA0, 0x6C, 0xC0, 0x6F),
            Color.FromArgb(0xA0, 0xE0, 0xA3, 0x3C),
            Color.FromArgb(0xA0, 0xB0, 0x7C, 0xD9),
            Color.FromArgb(0xA0, 0xE0, 0x6C, 0x75),
            Color.FromArgb(0xA0, 0x4F, 0xC1, 0xB8),
            Color.FromArgb(0xA0, 0xC8, 0xB4, 0x4A),
            Color.FromArgb(0xA0, 0x8C, 0x9B, 0xAA)
        };

        private readonly DispatcherTimer _debounce;
        private ParseResult _result;
        private string _sourcePath;
        private List<GeneratedFile> _generated = new List<GeneratedFile>();
        private bool _suppressTextChanged;
        private bool _updatingLists;

        public ProtocolStudioControl()
        {
            InitializeComponent();

            _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _debounce.Tick += (s, e) =>
            {
                _debounce.Stop();
                Reparse();
            };

            try
            {
                SampleCombo.ItemsSource = Samples.Names;
                SetDefinition(Samples.Load("SensorLink.pstudio"), null);
            }
            catch (Exception ex)
            {
                SetStatus("Could not load the bundled sample: " + ex.Message);
            }
        }

        // ================================================================== definition tab

        private void SetDefinition(string text, string path)
        {
            _suppressTextChanged = true;
            DefinitionBox.Text = text ?? string.Empty;
            _suppressTextChanged = false;
            _sourcePath = path;
            _generated.Clear();
            FilesCombo.ItemsSource = null;
            PreviewBox.Text = string.Empty;
            _debounce.Stop();
            Reparse();
        }

        private void DefinitionBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressTextChanged) return;
            _debounce.Stop();
            _debounce.Start();
        }

        private void Reparse()
        {
            _result = ProtocolParser.Parse(DefinitionBox.Text);

            List<DiagnosticRow> rows = _result.Diagnostics
                .OrderBy(d => d.Line)
                .Select(d => new DiagnosticRow(d))
                .ToList();
            DiagnosticsList.ItemsSource = rows;
            DiagnosticsHeader.Text = "Problems: " + _result.ErrorCount + " error" + (_result.ErrorCount == 1 ? string.Empty : "s")
                + ", " + _result.WarningCount + " warning" + (_result.WarningCount == 1 ? string.Empty : "s");

            RefreshMessageLists();
            RenderBitMap();

            if (_result.HasErrors) SetStatus("The definition has errors. Fix them to use the bit map, analyzer and generators.");
            else SetStatus(_result.Definition.Name + ": " + _result.Definition.Messages.Count + " message(s), " + _result.Definition.Enums.Count + " enum(s).");
        }

        private void OpenButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Protocol Studio definitions (*.pstudio)|*.pstudio|All files (*.*)|*.*",
                Title = "Open a protocol definition"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                SetDefinition(File.ReadAllText(dialog.FileName), dialog.FileName);
            }
            catch (Exception ex)
            {
                SetStatus("Could not open the file: " + ex.Message);
            }
        }

        private void ActiveDocButton_Click(object sender, RoutedEventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            LoadFromActiveDocument();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            SaveDefinition(false);
        }

        private void SampleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            string name = SampleCombo.SelectedItem as string;
            if (name == null) return;

            try
            {
                SetDefinition(Samples.Load(name), null);
            }
            catch (Exception ex)
            {
                SetStatus("Could not load the sample: " + ex.Message);
            }
            SampleCombo.SelectedIndex = -1;
        }

        private void DiagnosticsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            DiagnosticRow row = DiagnosticsList.SelectedItem as DiagnosticRow;
            if (row == null || row.Line <= 0) return;

            int index = row.Line - 1;
            if (index >= DefinitionBox.LineCount) return;

            int start = DefinitionBox.GetCharacterIndexFromLineIndex(index);
            DefinitionBox.Focus();
            DefinitionBox.Select(start, DefinitionBox.GetLineLength(index));
            DefinitionBox.ScrollToLine(index);
        }

        /// <summary>Loads the text of the document that is open in the Visual Studio editor.</summary>
        public bool LoadFromActiveDocument()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                DTE2 dte = Package.GetGlobalService(typeof(Microsoft.VisualStudio.Shell.Interop.SDTE)) as DTE2;
                EnvDTE.Document document = dte != null ? dte.ActiveDocument : null;
                if (document == null)
                {
                    SetStatus("No document is open in the editor.");
                    return false;
                }

                EnvDTE.TextDocument textDocument = document.Object("TextDocument") as EnvDTE.TextDocument;
                if (textDocument == null)
                {
                    SetStatus("The active document is not a text document.");
                    return false;
                }

                string text = textDocument.StartPoint.CreateEditPoint().GetText(textDocument.EndPoint);
                string path = System.IO.Path.IsPathRooted(document.FullName) ? document.FullName : null;
                SetDefinition(text, path);
                return true;
            }
            catch (Exception ex)
            {
                SetStatus("Could not read the active document: " + ex.Message);
                return false;
            }
        }

        private string SaveDefinition(bool forceDialog)
        {
            if (!forceDialog && !string.IsNullOrEmpty(_sourcePath))
            {
                try
                {
                    File.WriteAllText(_sourcePath, DefinitionBox.Text, new UTF8Encoding(false));
                    SetStatus("Saved " + _sourcePath);
                    return _sourcePath;
                }
                catch (Exception ex)
                {
                    SetStatus("Could not save: " + ex.Message);
                    return null;
                }
            }

            string suggested = _result != null ? NameUtil.ToPascal(_result.Definition.Name) : "Protocol";
            var dialog = new SaveFileDialog
            {
                Filter = "Protocol Studio definitions (*.pstudio)|*.pstudio|All files (*.*)|*.*",
                FileName = suggested + ".pstudio",
                Title = "Save the protocol definition"
            };
            if (dialog.ShowDialog() != true) return null;

            try
            {
                File.WriteAllText(dialog.FileName, DefinitionBox.Text, new UTF8Encoding(false));
                _sourcePath = dialog.FileName;
                SetStatus("Saved " + _sourcePath);
                return _sourcePath;
            }
            catch (Exception ex)
            {
                SetStatus("Could not save: " + ex.Message);
                return null;
            }
        }

        // ================================================================== bit map tab

        private void RefreshMessageLists()
        {
            _updatingLists = true;
            try
            {
                string previousMap = MessageCombo.SelectedItem as string;
                string previousSample = SampleMessageCombo.SelectedItem as string;

                List<string> names = (_result != null && !_result.HasErrors)
                    ? _result.Definition.Messages.Select(m => m.Name).ToList()
                    : new List<string>();

                MessageCombo.ItemsSource = names;
                SampleMessageCombo.ItemsSource = names.ToList();

                MessageCombo.SelectedItem = previousMap != null && names.Contains(previousMap) ? previousMap : (names.Count > 0 ? names[0] : null);
                SampleMessageCombo.SelectedItem = previousSample != null && names.Contains(previousSample) ? previousSample : (names.Count > 0 ? names[0] : null);
            }
            finally
            {
                _updatingLists = false;
            }
        }

        private void MessageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingLists) return;
            RenderBitMap();
        }

        private MessageDefinition SelectedMessage(ComboBox combo)
        {
            string name = combo.SelectedItem as string;
            if (name == null || _result == null || _result.HasErrors) return null;
            return _result.Definition.FindMessage(name);
        }

        private void RenderBitMap()
        {
            BitMapCanvas.Children.Clear();
            BitMapCanvas.Width = 0;
            BitMapCanvas.Height = 0;
            FieldsList.ItemsSource = null;
            MessageSummary.Text = string.Empty;

            if (_result == null || _result.HasErrors)
            {
                AddNote("Fix the errors on the Definition tab to see the bit map.");
                return;
            }

            MessageDefinition message = SelectedMessage(MessageCombo);
            if (message == null)
            {
                AddNote("Add a message to the definition to see its bit map.");
                return;
            }

            const double cellWidth = 54;
            const double rowHeight = 34;
            const double left = 64;
            const double top = 22;

            int totalRows = Math.Max(1, message.TotalBytes);
            int rows = Math.Min(totalRows, MaxBitMapRows);

            MessageSummary.Text = message.TotalBytes + " bytes, " + message.TotalBits + " bits, " + message.Fields.Count + " fields";

            for (int c = 0; c < 8; c++)
            {
                AddLabel("bit " + (7 - c), left + c * cellWidth, 0, cellWidth, top, true, true);
            }

            for (int r = 0; r < rows; r++)
            {
                AddLabel("byte " + r, 0, top + r * rowHeight, left - 4, rowHeight, false, true);
            }

            int colorIndex = 0;
            foreach (FieldDefinition field in message.Fields)
            {
                Color color = field.Kind == FieldKind.Checksum
                    ? Color.FromArgb(0xA0, 0x9A, 0x9A, 0x9A)
                    : Palette[colorIndex % Palette.Length];
                colorIndex++;

                int start = field.BitOffset;
                int end = field.BitOffset + field.BitWidth;
                int firstRow = start / 8;
                int lastRow = (end - 1) / 8;

                for (int row = firstRow; row <= lastRow && row < rows; row++)
                {
                    int segStart = Math.Max(start, row * 8) - row * 8;
                    int segEnd = Math.Min(end, row * 8 + 8) - row * 8;

                    string label = row == firstRow ? field.Name : "... " + field.Name;
                    if (row == firstRow && field.HasConst) label += " = 0x" + field.ConstRaw.ToString("X");

                    var border = new Border
                    {
                        Width = (segEnd - segStart) * cellWidth,
                        Height = rowHeight,
                        Background = new SolidColorBrush(color),
                        BorderThickness = new Thickness(1),
                        ToolTip = field.Name + "  " + field.TypeText + "  (" + field.BitWidth + " bits, offset " + (field.BitOffset / 8) + "." + (field.BitOffset % 8) + ")"
                            + (FieldDescriber.Describe(field).Length > 0 ? Environment.NewLine + FieldDescriber.Describe(field) : string.Empty)
                    };
                    border.SetResourceReference(Border.BorderBrushProperty, Microsoft.VisualStudio.Shell.VsBrushes.ToolWindowBackgroundKey);

                    var text = new TextBlock
                    {
                        Text = label,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(3, 0, 3, 0)
                    };
                    text.SetResourceReference(TextBlock.ForegroundProperty, Microsoft.VisualStudio.Shell.VsBrushes.ToolWindowTextKey);
                    border.Child = text;

                    Canvas.SetLeft(border, left + segStart * cellWidth);
                    Canvas.SetTop(border, top + row * rowHeight);
                    BitMapCanvas.Children.Add(border);
                }
            }

            double height = top + rows * rowHeight + 4;
            if (totalRows > rows)
            {
                AddLabel("... " + (totalRows - rows) + " more bytes not drawn", left, height, 8 * cellWidth, 20, false, false);
                height += 24;
            }

            BitMapCanvas.Width = left + 8 * cellWidth + 8;
            BitMapCanvas.Height = height;

            FieldsList.ItemsSource = message.Fields.Select(f => new FieldRow
            {
                Offset = (f.BitOffset / 8) + "." + (f.BitOffset % 8),
                Bits = f.BitWidth.ToString(),
                Name = f.Name,
                Type = f.TypeText,
                Details = FieldDescriber.Describe(f)
            }).ToList();
        }

        private void AddLabel(string text, double x, double y, double width, double height, bool center, bool dim)
        {
            var block = new TextBlock
            {
                Text = text,
                Width = width,
                Height = height,
                TextAlignment = center ? TextAlignment.Center : TextAlignment.Left,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            block.SetResourceReference(TextBlock.ForegroundProperty,
                dim ? Microsoft.VisualStudio.Shell.VsBrushes.GrayTextKey : Microsoft.VisualStudio.Shell.VsBrushes.ToolWindowTextKey);
            Canvas.SetLeft(block, x);
            Canvas.SetTop(block, y + (height > 20 ? (height - 16) / 2 : 0));
            BitMapCanvas.Children.Add(block);
        }

        private void AddNote(string text)
        {
            AddLabel(text, 4, 4, 520, 22, false, true);
            BitMapCanvas.Width = 540;
            BitMapCanvas.Height = 40;
        }

        // ================================================================== analyzer tab

        private void AnalyzeButton_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureValid()) return;

            List<ParsedPacket> packets = HexUtil.ParseLines(HexInput.Text);
            if (packets.Count == 0)
            {
                AnalysisOutput.Text = "Paste one or more packets as hex in the box above, one packet per line.";
                return;
            }

            var sb = new StringBuilder();
            int number = 1;
            foreach (ParsedPacket packet in packets)
            {
                sb.AppendLine(PacketAnalyzer.Format(_result.Definition, packet, number));
                sb.AppendLine(new string('-', 60));
                number++;
            }

            AnalysisOutput.Text = sb.ToString();
            SetStatus("Analyzed " + packets.Count + " packet(s).");
        }

        private void BuildSampleButton_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureValid()) return;

            MessageDefinition message = SelectedMessage(SampleMessageCombo);
            if (message == null)
            {
                SetStatus("The definition has no message to build a sample from.");
                return;
            }

            var sb = new StringBuilder(HexInput.Text);
            if (sb.Length > 0 && !HexInput.Text.EndsWith("\n", StringComparison.Ordinal)) sb.AppendLine();

            foreach (TestVector vector in SampleBuilder.BuildVectors(_result.Definition, message).Take(3))
            {
                sb.AppendLine("# " + message.Name + ": " + vector.Label);
                sb.AppendLine(vector.Hex);
            }

            HexInput.Text = sb.ToString();
            SetStatus("Inserted sample packets for " + message.Name + ".");
        }

        // ================================================================== generate tab

        private bool EnsureValid()
        {
            if (_result == null || _result.HasErrors)
            {
                SetStatus("Fix the errors on the Definition tab first.");
                return false;
            }
            return true;
        }

        private bool BuildGenerated()
        {
            if (!EnsureValid()) return false;

            string ns = NamespaceBox.Text.Trim();
            if (!NameUtil.IsValidNamespace(ns))
            {
                SetStatus("The C# namespace is not valid. Use names like MyCompany.Protocols.");
                return false;
            }

            try
            {
                var options = new CSharpOptions
                {
                    Namespace = ns,
                    IncludeRuntime = RuntimeCheck.IsChecked == true,
                    IncludeDecoder = DecoderCheck.IsChecked == true
                };

                var files = new List<GeneratedFile>(CSharpGenerator.Generate(_result.Definition, options));
                if (DocsCheck.IsChecked == true) files.Add(MarkdownGenerator.Generate(_result.Definition));

                _generated = files;
                FilesCombo.ItemsSource = files.Select(f => f.FileName).ToList();
                FilesCombo.SelectedIndex = 0;
                SetStatus("Generated " + files.Count + " file(s). Use 'Write files' to save them.");
                return true;
            }
            catch (Exception ex)
            {
                SetStatus("Generation failed: " + ex.Message);
                return false;
            }
        }

        private void GenerateButton_Click(object sender, RoutedEventArgs e)
        {
            BuildGenerated();
        }

        private void FilesCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int index = FilesCombo.SelectedIndex;
            PreviewBox.Text = index >= 0 && index < _generated.Count ? _generated[index].Content : string.Empty;
        }

        private void CopyButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(PreviewBox.Text))
            {
                SetStatus("Nothing to copy yet. Click Generate first.");
                return;
            }

            try
            {
                Clipboard.SetText(PreviewBox.Text);
                SetStatus("Copied to the clipboard.");
            }
            catch (Exception ex)
            {
                SetStatus("Could not copy: " + ex.Message);
            }
        }

        private void WriteButton_Click(object sender, RoutedEventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_generated.Count == 0 && !BuildGenerated()) return;
            WriteGenerated();
        }

        /// <summary>Generates all files and writes them next to the definition. Used by the menu command.</summary>
        public void GenerateAndWrite()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (!BuildGenerated()) return;
            WriteGenerated();
        }

        private void WriteGenerated()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            string sourcePath = _sourcePath;
            if (string.IsNullOrEmpty(sourcePath))
            {
                sourcePath = SaveDefinition(true);
                if (sourcePath == null) return;
            }

            try
            {
                string folder = System.IO.Path.GetDirectoryName(sourcePath);
                var written = new List<string>();
                foreach (GeneratedFile file in _generated)
                {
                    string path = System.IO.Path.Combine(folder, file.FileName);
                    File.WriteAllText(path, file.Content, new UTF8Encoding(false));
                    written.Add(path);
                }

                AddToProject(written);
                OpenInEditor(written[0]);
                SetStatus("Wrote " + written.Count + " file(s) to " + folder);
            }
            catch (Exception ex)
            {
                SetStatus("Could not write the files: " + ex.Message);
            }
        }

        private void AddToProject(IEnumerable<string> paths)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                DTE2 dte = Package.GetGlobalService(typeof(Microsoft.VisualStudio.Shell.Interop.SDTE)) as DTE2;
                if (dte == null || string.IsNullOrEmpty(_sourcePath)) return;

                EnvDTE.ProjectItem sourceItem = dte.Solution.FindProjectItem(_sourcePath);
                EnvDTE.Project project = sourceItem != null ? sourceItem.ContainingProject : null;
                if (project == null) return;

                foreach (string path in paths)
                {
                    try
                    {
                        project.ProjectItems.AddFromFile(path);
                    }
                    catch
                    {
                        // SDK-style projects already include the file through globbing.
                    }
                }
            }
            catch
            {
                // Adding to the project is a convenience; the files are already on disk.
            }
        }

        private void OpenInEditor(string path)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                DTE2 dte = Package.GetGlobalService(typeof(Microsoft.VisualStudio.Shell.Interop.SDTE)) as DTE2;
                if (dte != null) dte.ItemOperations.OpenFile(path);
            }
            catch
            {
                // Opening the file is optional.
            }
        }

        private void SetStatus(string text)
        {
            StatusText.Text = text;
            StatusText.ToolTip = text;
        }
    }
}
