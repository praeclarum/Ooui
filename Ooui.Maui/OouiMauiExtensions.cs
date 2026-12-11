using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Hosting;
using Ooui.Maui.Handlers;
using MauiButton = Microsoft.Maui.Controls.Button;
using MauiContentView = Microsoft.Maui.Controls.ContentView;
using MauiLabel = Microsoft.Maui.Controls.Label;
using MauiLayout = Microsoft.Maui.Controls.Layout;
using MauiListView = Microsoft.Maui.Controls.ListView;
using MauiRefreshView = Microsoft.Maui.Controls.RefreshView;

namespace Ooui.Maui;

public static class OouiMauiExtensions
{
    /// <summary>Registers the experimental Ooui handlers for a server-hosted MAUI application.</summary>
    /// <param name="builder">The app builder.</param>
    /// <param name="configure">Changes the <see cref="OouiOptions"/>, such as where the font files are served from.</param>
    public static MauiAppBuilder UseOoui(this MauiAppBuilder builder, Action<OouiOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // MAUI's handlers move, hide and bring back elements: they need the DOM's rules for nodes.
        Node.UseDomSemantics = true;
        var options = new OouiOptions();
        configure?.Invoke(options);
        builder.Services.Replace(ServiceDescriptor.Singleton(options));
        // ConfigureFonts hands its fonts to this registrar; sessions turn them into @font-face rules.
        builder.Services.Replace(ServiceDescriptor.Singleton<IFontRegistrar, OouiFontRegistrar>());
        // DisplayAlertAsync, DisplayActionSheetAsync and DisplayPromptAsync render as HTML dialogs.
        builder.Services.TryAddSingleton<Microsoft.Maui.Controls.Platform.IAlertManagerSubscription, OouiDialogs>();
        RegisterValueConverter();
        OouiDeviceFallback.InstallIfMissing();
        var dispatcher = new OouiDispatcher();
        DispatcherProvider.SetCurrent(dispatcher);
        builder.Services.TryAddSingleton<IDispatcher>(dispatcher);
        builder.Services.ConfigureMauiHandlers(handlers =>
        {
            handlers.AddHandler<MauiLabel, LabelHandler>();
            handlers.AddHandler<MauiButton, ButtonHandler>();
            handlers.AddHandler<MauiLayout, LayoutHandler>();
            handlers.AddHandler<VerticalStackLayout, LayoutHandler>();
            handlers.AddHandler<HorizontalStackLayout, LayoutHandler>();
            handlers.AddHandler<Entry, EntryHandler>();
            handlers.AddHandler<Editor, EditorHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.CheckBox, CheckBoxHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Switch, SwitchHandler>();
            handlers.AddHandler<Slider, SliderHandler>();
            handlers.AddHandler<Stepper, StepperHandler>();
            handlers.AddHandler<Picker, PickerHandler>();
            handlers.AddHandler<DatePicker, DatePickerHandler>();
            handlers.AddHandler<TimePicker, TimePickerHandler>();
            handlers.AddHandler<SearchBar, SearchBarHandler>();
            handlers.AddHandler<Grid, GridHandler>();
            handlers.AddHandler<FlexLayout, FlexLayoutHandler>();
            handlers.AddHandler<ScrollView, ScrollViewHandler>();
            handlers.AddHandler<CollectionView, CollectionViewHandler>();
            handlers.AddHandler<MauiRefreshView, RefreshViewHandler>();
            // ListView is deprecated in MAUI but supported for existing apps.
#pragma warning disable CS0618
            handlers.AddHandler<MauiListView, ListViewHandler>();
#pragma warning restore CS0618
            handlers.AddHandler<Border, BorderHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Image, ImageHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.RadioButton, RadioButtonHandler>();
            handlers.AddHandler<ImageButton, ImageButtonHandler>();
            handlers.AddHandler<ProgressBar, ProgressBarHandler>();
            handlers.AddHandler<ActivityIndicator, ActivityIndicatorHandler>();
            handlers.AddHandler<BoxView, BoxViewHandler>();
            handlers.AddHandler<ContentPage, ContentViewHandler>();
            handlers.AddHandler<MauiContentView, ContentViewHandler>();
            handlers.AddHandler<IContentView, ContentViewHandler>();
            handlers.AddHandler<NavigationPage, NavigationPageHandler>();
            handlers.AddHandler<TabbedPage, TabbedPageHandler>();
            handlers.AddHandler<Shell, ShellHandler>();
            handlers.AddHandler<FlyoutPage, FlyoutPageHandler>();
            handlers.AddHandler<CarouselView, CarouselViewHandler>();
            handlers.AddHandler<IndicatorView, IndicatorViewHandler>();
            handlers.AddHandler<SwipeView, Handlers.SwipeViewHandler>();
            handlers.AddHandler<GraphicsView, Handlers.GraphicsViewHandler>();
            // MAUI registers each shape on its own, so each one is replaced.
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.Rectangle, Handlers.ShapeViewHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.RoundRectangle, Handlers.ShapeViewHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.Ellipse, Handlers.ShapeViewHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.Line, Handlers.ShapeViewHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.Polyline, Handlers.ShapeViewHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.Polygon, Handlers.ShapeViewHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.Path, Handlers.ShapeViewHandler>();
            handlers.AddHandler<Microsoft.Maui.Controls.Shapes.Shape, Handlers.ShapeViewHandler>();
            handlers.AddHandler<WebView, Handlers.WebViewHandler>();
            handlers.AddHandler<HybridWebView, Handlers.HybridWebViewHandler>();
#pragma warning disable CS0618 // TableView is deprecated in MAUI but supported for existing apps.
            handlers.AddHandler<TableView, Handlers.TableViewHandler>();
#pragma warning restore CS0618
        });
        // PushModalAsync and Shell's modal presentation show pages in a layer above the window.
        builder.Services.TryAddSingleton<Microsoft.Maui.Controls.Platform.IModalNavigationPlatformFactory, OouiModalNavigationFactory>();
        return builder;
    }

    const string ValueConverterProviderType = "Microsoft.Maui.Controls.Xaml.ValueConverterProvider";

    /// <summary>
    /// Trigger and DataTrigger compare a XAML value such as <c>Value="True"</c> with the bound value through a
    /// converter that MAUI finds with DependencyService. The platform builds register it on start; here the
    /// assembly scan can come up empty in a trimmed WebAssembly app, and then such a trigger never fires.
    /// </summary>
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, ValueConverterProviderType, "Microsoft.Maui.Controls")]
    [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "The converter's constructor is kept by DynamicDependency.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Register<T> has no static state that depends on T's layout.")]
    static void RegisterValueConverter()
    {
        var converter = typeof(BindingCondition).Assembly.GetType(ValueConverterProviderType);
        var register = typeof(DependencyService).GetMethods()
            .FirstOrDefault(method => method.Name == nameof(DependencyService.Register) && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1);
        if (converter is not null && register is not null)
            register.MakeGenericMethod(converter).Invoke(null, null);
    }
}
