using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace CloudyWing.DesktopKit.Testing.Components;

/// <summary>
/// 以顯示文字與 <c>aria-label</c> 查詢元素，不依賴 MudBlazor 內部 CSS 類別。
/// </summary>
public static class ElementQueries {
    /// <summary>
    /// 以按鈕的可見文字或 <c>aria-label</c> 取得按鈕，找不到時擲出例外。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要查詢的已繪製元件。</param>
    /// <param name="text">按鈕的可見文字或 <c>aria-label</c>，可見文字的空白已正規化為單一空格後比對。</param>
    /// <returns>第一個符合的按鈕。</returns>
    /// <exception cref="InvalidOperationException">找不到符合的按鈕。</exception>
    public static IElement FindButton<TComponent>(this IRenderedComponent<TComponent> component, string text)
        where TComponent : IComponent {
        IElement? button = component.FindAll("button")
            .FirstOrDefault(element => Matches(element, text));

        return button ?? throw new InvalidOperationException($"找不到文字為「{text}」的按鈕。");
    }

    /// <summary>
    /// 判斷畫面上是否存在指定文字的按鈕。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要查詢的已繪製元件。</param>
    /// <param name="text">按鈕的可見文字或 <c>aria-label</c>，可見文字的空白已正規化為單一空格後比對。</param>
    /// <returns>存在符合的按鈕則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public static bool HasButton<TComponent>(this IRenderedComponent<TComponent> component, string text)
        where TComponent : IComponent {
        return component.FindAll("button").Any(element => Matches(element, text));
    }

    /// <summary>
    /// 依標籤取得元素：先找第一個 <c>aria-label</c> 等於標籤的元素，
    /// 再找文字等於標籤的 <c>label</c>（以其 <c>for</c> 指向的 <c>id</c> 取得元素），都找不到時擲出例外。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要查詢的已繪製元件。</param>
    /// <param name="label">元素的 <c>aria-label</c>，或 <c>label</c> 元素的文字。</param>
    /// <returns>第一個符合的元素。</returns>
    /// <exception cref="InvalidOperationException">找不到標籤對應的元素時。</exception>
    public static IElement FindByLabel<TComponent>(this IRenderedComponent<TComponent> component, string label)
        where TComponent : IComponent {
        IElement? byAria = component.FindAll("[aria-label]")
            .FirstOrDefault(element => element.GetAttribute("aria-label") == label);

        if (byAria is not null) {
            return byAria;
        }

        foreach (IElement labelElement in component.FindAll("label[for]")) {
            if (labelElement.TextContent.Trim() != label) {
                continue;
            }

            string? targetId = labelElement.GetAttribute("for");
            IElement? target = string.IsNullOrEmpty(targetId)
                ? null
                : component.FindAll("[id]").FirstOrDefault(element => element.Id == targetId);

            if (target is not null) {
                return target;
            }
        }

        throw new InvalidOperationException($"找不到標籤為「{label}」的元素。");
    }

    /// <summary>
    /// 判斷元素是否為停用狀態。
    /// </summary>
    /// <param name="element">要判斷的元素。</param>
    /// <returns>元素含 <c>disabled</c> 屬性則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public static bool IsDisabled(this IElement element) {
        return element.HasAttribute("disabled");
    }

    /// <summary>
    /// 取得元件目前輸出的純文字，空白已正規化為單一空格。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要讀取的已繪製元件。</param>
    /// <returns>元件輸出的純文字。</returns>
    public static string GetVisibleText<TComponent>(this IRenderedComponent<TComponent> component)
        where TComponent : IComponent {
        return NormalizeText(component.Nodes.Select(node => node.TextContent));
    }

    /// <summary>
    /// 以標籤（可存取性名稱）取得 <c>MudSelect</c> 的下拉輸入框，找不到時擲出例外。
    /// 以 ARIA 角色 <c>combobox</c> 查詢，不依賴 MudBlazor 的 CSS 類別。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要查詢的已繪製元件。</param>
    /// <param name="label">下拉選單的 <c>aria-label</c>。</param>
    /// <returns>第一個符合的下拉輸入框。</returns>
    /// <exception cref="InvalidOperationException">找不到符合的下拉選單。</exception>
    public static IElement GetSelect<TComponent>(this IRenderedComponent<TComponent> component, string label)
        where TComponent : IComponent {
        IElement? select = component.FindAll("[role=combobox]")
            .FirstOrDefault(element => element.GetAttribute("aria-label") == label);

        return select ?? throw new InvalidOperationException($"找不到名稱為「{label}」的下拉選單。");
    }

    /// <summary>
    /// 展開以標籤指定的下拉選單。<c>MudSelect</c> 在包住輸入框的容器上處理 <c>mousedown</c>，
    /// 這裡由輸入框往上找到第一個註冊該事件的元素（bUnit 以 <c>blazor:onmousedown</c> 屬性標記）。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要操作的已繪製元件。</param>
    /// <param name="label">下拉選單的 <c>aria-label</c>。</param>
    /// <exception cref="InvalidOperationException">找不到符合的下拉選單，或下拉選單沒有可展開的容器。</exception>
    public static void OpenSelect<TComponent>(this IRenderedComponent<TComponent> component, string label)
        where TComponent : IComponent {
        IElement? host = component.GetSelect(label);

        while (host is not null && !host.HasAttribute("blazor:onmousedown")) {
            host = host.ParentElement;
        }

        if (host is null) {
            throw new InvalidOperationException($"下拉選單「{label}」沒有可展開的容器。");
        }

        host.MouseDown();
    }

    /// <summary>
    /// 取得以標籤指定的下拉選單目前顯示的文字。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要讀取的已繪製元件。</param>
    /// <param name="label">下拉選單的 <c>aria-label</c>。</param>
    /// <returns>下拉輸入框目前的值；沒有值時為空字串。</returns>
    /// <exception cref="InvalidOperationException">找不到符合的下拉選單。</exception>
    public static string GetSelectedText<TComponent>(this IRenderedComponent<TComponent> component, string label)
        where TComponent : IComponent {
        return component.GetSelect(label).GetAttribute("value") ?? "";
    }

    /// <summary>
    /// 取得已展開的選項文字，依畫面順序排列。選項在 popover 內渲染，需傳入 <c>MudPopoverProvider</c>。
    /// </summary>
    /// <param name="provider">繪製 popover 內容的 <c>MudPopoverProvider</c>。</param>
    /// <returns>各選項的文字，空白已正規化為單一空格。</returns>
    public static IReadOnlyList<string> GetOptionTexts(this IRenderedComponent<MudPopoverProvider> provider) {
        return provider.FindAll("[role=option]")
            .Select(option => NormalizeText([option.TextContent]))
            .ToList();
    }

    /// <summary>
    /// 在已展開的選項中以顯示文字選取，找不到時擲出例外。
    /// </summary>
    /// <param name="provider">繪製 popover 內容的 <c>MudPopoverProvider</c>。</param>
    /// <param name="optionText">選項的顯示文字，空白已正規化為單一空格後比對。</param>
    /// <exception cref="InvalidOperationException">找不到符合的選項。</exception>
    public static void PickOption(this IRenderedComponent<MudPopoverProvider> provider, string optionText) {
        IElement? option = provider.FindAll("[role=option]")
            .FirstOrDefault(element => NormalizeText([element.TextContent]) == optionText);

        (option ?? throw new InvalidOperationException($"找不到文字為「{optionText}」的選項。")).Click();
    }

    /// <summary>
    /// 以顯示文字取得 <c>MudToggleGroup</c> 的切換項目，找不到時擲出例外。
    /// 以 ARIA 角色 <c>checkbox</c> 查詢，不依賴 MudBlazor 的 CSS 類別。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要查詢的已繪製元件。</param>
    /// <param name="text">切換項目的顯示文字，空白已正規化為單一空格後比對。</param>
    /// <returns>第一個符合的切換項目。</returns>
    /// <exception cref="InvalidOperationException">找不到符合的切換項目。</exception>
    public static IElement FindToggleItem<TComponent>(this IRenderedComponent<TComponent> component, string text)
        where TComponent : IComponent {
        IElement? item = component.FindAll("[role=checkbox]")
            .FirstOrDefault(element => NormalizeText([element.TextContent]) == text);

        return item ?? throw new InvalidOperationException($"找不到文字為「{text}」的切換項目。");
    }

    /// <summary>
    /// 判斷切換項目或選單項目是否為選取狀態，依 <c>aria-checked</c> 判定。
    /// </summary>
    /// <param name="element">要判斷的切換項目或選單項目。</param>
    /// <returns><c>aria-checked</c> 為 <c>true</c> 則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public static bool IsPressed(this IElement element) {
        return element.GetAttribute("aria-checked") == "true";
    }

    /// <summary>
    /// 以顯示文字取得單選項目，找不到時擲出例外。回傳的是包住輸入框的 <c>label</c>，以 <see cref="GetInput" /> 取得輸入框後操作。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要查詢的已繪製元件。</param>
    /// <param name="label">單選項目的顯示文字，空白已正規化為單一空格後比對。</param>
    /// <returns>第一個符合的單選項目的 <c>label</c> 元素。</returns>
    /// <exception cref="InvalidOperationException">找不到符合的單選項目。</exception>
    public static IElement FindRadio<TComponent>(this IRenderedComponent<TComponent> component, string label)
        where TComponent : IComponent {
        IElement? radio = component.FindAll("label")
            .FirstOrDefault(element => element.QuerySelector("input[type=radio]") is not null
                && NormalizeText([element.TextContent]) == label);

        return radio ?? throw new InvalidOperationException($"找不到文字為「{label}」的單選項目。");
    }

    /// <summary>
    /// 以顯示文字取得開關或勾選框，找不到時擲出例外。回傳的是包住輸入框的 <c>label</c>，以 <see cref="GetInput" /> 取得輸入框後操作。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要查詢的已繪製元件。</param>
    /// <param name="label">開關或勾選框的顯示文字，空白已正規化為單一空格後比對。</param>
    /// <returns>第一個符合的開關或勾選框的 <c>label</c> 元素。</returns>
    /// <exception cref="InvalidOperationException">找不到符合的開關或勾選框。</exception>
    public static IElement FindCheckbox<TComponent>(this IRenderedComponent<TComponent> component, string label)
        where TComponent : IComponent {
        IElement? checkbox = component.FindAll("label")
            .FirstOrDefault(element => element.QuerySelector("input[type=checkbox]") is not null
                && NormalizeText([element.TextContent]) == label);

        return checkbox ?? throw new InvalidOperationException($"找不到文字為「{label}」的開關或勾選框。");
    }

    /// <summary>
    /// 取得單選項目、開關或勾選框內的輸入框，點擊或變更都在輸入框上進行。
    /// </summary>
    /// <param name="element">單選項目、開關或勾選框的 <c>label</c> 元素。</param>
    /// <returns>元素內的第一個輸入框。</returns>
    /// <exception cref="InvalidOperationException">元素內沒有輸入框。</exception>
    public static IElement GetInput(this IElement element) {
        return element.QuerySelector("input") ?? throw new InvalidOperationException("元素內沒有輸入框。");
    }

    /// <summary>
    /// 判斷單選項目或勾選項目是否已勾選，讀取其內的輸入框狀態。
    /// </summary>
    /// <param name="element">單選項目、勾選項目的 <c>label</c> 元素，或輸入框本身。</param>
    /// <returns>輸入框含 <c>checked</c> 屬性則為 <see langword="true" />；找不到輸入框或未勾選則為 <see langword="false" />。</returns>
    public static bool IsChecked(this IElement element) {
        IElement? input = element.TagName.Equals("INPUT", StringComparison.OrdinalIgnoreCase)
            ? element
            : element.QuerySelector("input");

        return input is not null && input.HasAttribute("checked");
    }

    /// <summary>
    /// 展開以可存取名稱指定的選單。
    /// </summary>
    /// <typeparam name="TComponent">元件型別。</typeparam>
    /// <param name="component">要操作的已繪製元件。</param>
    /// <param name="label">開啟選單的按鈕的可見文字或 <c>aria-label</c>。</param>
    /// <exception cref="InvalidOperationException">找不到符合的按鈕。</exception>
    public static void OpenMenu<TComponent>(this IRenderedComponent<TComponent> component, string label)
        where TComponent : IComponent {
        component.FindButton(label).Click();
    }

    /// <summary>
    /// 在已展開的選單中以顯示文字取得選單項目，找不到時擲出例外。選單項目在 popover 內渲染，需傳入 <c>MudPopoverProvider</c>。
    /// </summary>
    /// <param name="provider">繪製 popover 內容的 <c>MudPopoverProvider</c>。</param>
    /// <param name="text">選單項目的顯示文字，空白已正規化為單一空格後比對。</param>
    /// <returns>第一個符合的選單項目。</returns>
    /// <exception cref="InvalidOperationException">找不到符合的選單項目。</exception>
    public static IElement FindMenuItem(this IRenderedComponent<MudPopoverProvider> provider, string text) {
        IElement? item = provider.FindAll("[role^=menuitem]")
            .FirstOrDefault(element => NormalizeText([element.TextContent]) == text);

        return item ?? throw new InvalidOperationException($"找不到文字為「{text}」的選單項目。");
    }

    /// <summary>
    /// 取得已展開選單的項目文字，依畫面順序排列。
    /// </summary>
    /// <param name="provider">繪製 popover 內容的 <c>MudPopoverProvider</c>。</param>
    /// <returns>各選單項目的文字，空白已正規化為單一空格。</returns>
    public static IReadOnlyList<string> GetMenuItemTexts(this IRenderedComponent<MudPopoverProvider> provider) {
        return provider.FindAll("[role^=menuitem]")
            .Select(item => NormalizeText([item.TextContent]))
            .ToList();
    }

    private static string NormalizeText(IEnumerable<string> parts) {
        return string.Join(' ', string.Join(' ', parts).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static bool Matches(IElement element, string text) {
        string content = string.Join(' ', element.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return content == text || element.GetAttribute("aria-label") == text;
    }
}
