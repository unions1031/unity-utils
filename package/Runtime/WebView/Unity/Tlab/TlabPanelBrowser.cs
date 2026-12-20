// 코드로 RawImage·해상도·캡처 방식을 정할 수 있게 한 TLab WebView(WebViewPanel 전용)
using System;
using System.Reflection;
using TLab.WebView;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UnityUtils.WebView.Tlab
{
    internal sealed class TlabPanelBrowser : TLab.WebView.WebView
    {
        private static readonly FieldInfo EventCallbackField =
            typeof(Browser).GetField("m_eventCallback", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo IntentFiltersField =
            typeof(Browser).GetField("m_intentFilters", BindingFlags.Instance | BindingFlags.NonPublic);

        public void Configure(RawImage image, Vector2Int size)
        {
            m_rawImage = image;
            m_captureMode = CaptureMode.ByteBuffer; // TLab 권장(안정성)
            InitResolution(size, size);
            // 인스펙터 없이 붙이면 직렬화 객체가 비어 있어, Android 초기화(InitNativePlugin)가 null 예외로 멈춥니다.
            InitOption("about:blank", m_fps, downloadOption ?? new Download.Option());
            if (IntentFiltersField != null && IntentFiltersField.GetValue(this) == null)
                IntentFiltersField.SetValue(this, Array.Empty<string>());
            // 코드로 붙이면 이벤트 묶음과 그 안의 UnityEvent가 비어 있어, TLab이 이벤트를 낼 때 null 예외가 납니다.
            if (EventCallbackField == null)
                return;
            var callback = EventCallbackField.GetValue(this);
            if (callback == null)
            {
                callback = Activator.CreateInstance(EventCallbackField.FieldType);
                EventCallbackField.SetValue(this, callback);
            }
            foreach (var field in callback.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (typeof(UnityEventBase).IsAssignableFrom(field.FieldType) && field.GetValue(callback) == null)
                    field.SetValue(callback, Activator.CreateInstance(field.FieldType));
            }
        }
    }
}
