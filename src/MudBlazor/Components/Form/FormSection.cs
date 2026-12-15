#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using MudBlazor.Interfaces;

namespace MudBlazor
{
    /// <summary>
    /// Fork: a part of a <see cref="MudForm"/> that knows whether one of ITS fields is invalid, so a host can open the collapsed
    /// panel or the inactive tab the field sits in. It hands every call on to the surrounding form, so the form validates as before.
    /// </summary>
    public class FormSection : ComponentBase, IForm
    {
        private readonly HashSet<IFormComponent> _controls = new();

        [CascadingParameter] private IForm? Parent { get; set; }

        [Parameter] public RenderFragment? ChildContent { get; set; }

        /// <summary>Called when a field of this section reported an error (once per report, so debounce in the host).</summary>
        [Parameter] public Action? OnInvalid { get; set; }

        public bool HasErrors => _controls.Any(x => x.HasErrors);

        bool IForm.IsValid => Parent?.IsValid ?? true;

        string[] IForm.Errors => Parent?.Errors ?? Array.Empty<string>();

        object? IForm.Model
        {
            get => Parent?.Model;
            set { if (Parent != null) Parent.Model = value; }
        }

        void IForm.FieldChanged(IFormComponent formControl, object? newValue) => Parent?.FieldChanged(formControl, newValue);

        void IForm.Add(IFormComponent formControl)
        {
            _controls.Add(formControl);
            Parent?.Add(formControl);
        }

        void IForm.Remove(IFormComponent formControl)
        {
            _controls.Remove(formControl);
            Parent?.Remove(formControl);
        }

        void IForm.Update(IFormComponent formControl)
        {
            Parent?.Update(formControl);
            if (formControl.HasErrors) OnInvalid?.Invoke();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<IForm>>(0);
            builder.AddAttribute(1, nameof(CascadingValue<IForm>.Value), (IForm)this);
            builder.AddAttribute(2, nameof(CascadingValue<IForm>.IsFixed), true);
            builder.AddAttribute(3, nameof(CascadingValue<IForm>.ChildContent), ChildContent);
            builder.CloseComponent();
        }
    }
}
