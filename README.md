# Notion-lite
My version of Notion wrote with C# WPF
## Checklist Row Builder

`BuildChecklistRow(NoteBlock block)` is a helper method that dynamically generates an interactive checklist row (`UIElement`) for a block-based note editor in WPF / XAML-based .NET desktop apps.

### Features
- **Interactive CheckBox & TextBox layout:** Renders a two-column `Grid` with an auto-sized checkbox and a star-sized, borderless, transparent, text-wrapping input field.
- **Visual completion state:** Automatically applies a strikethrough effect and dims text opacity (`0.65`) when an item is checked.
- **Two-way state syncing:** Listens to `Checked`, `Unchecked`, and `TextChanged` events to update the underlying `NoteBlock` model and trigger `OnNoteBlockChanged(block)` for persistence or UI updates.

### Usage
```csharp
UIElement row = BuildChecklistRow(noteBlock);
editorPanel.Children.Add(row);
