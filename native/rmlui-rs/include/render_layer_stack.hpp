#pragma once

#include "render_layer_scope.hpp"
#include "render_manager_identity.hpp"
#include <utility>
#include <vector>

namespace sharp {

// Owned by one synchronous drawing callback. Saved clip lists borrow native geometry
// and transforms that stay alive until the callback has unwound every layer.
struct RenderLayerStack {
    Rml::RenderManager* manager;
    RenderManagerIdentity& resources;
    bool state_dirty = false;
    enum class LayerMode { Color, MaskedColor, Alpha, Backdrop, FilteredColor };
    struct LayerFrame {
        Rml::FilterHandleList filters;
        Rml::RenderState state;
        Rml::LayerHandle destination;
        Rml::BlendMode blend;
        bool state_dirty;
        bool synthetic_scissor = false;
        Rml::LayerHandle source = {};
        bool restore_failed = false;
        LayerMode mode = LayerMode::Color;
        Rml::CompiledFilter captured_mask{};
        Rml::LayerHandle backdrop_source = {};
        bool backdrop_ready = false;
    };
    std::vector<LayerFrame> layers;

    RenderLayerStack(Rml::RenderManager* manager, RenderManagerIdentity& resources)
        : manager(manager), resources(resources) {}

    static bool expands_scissor(Rml::RenderManager& manager, Rml::Rectanglei previous) {
        if (!previous.Valid()) return false;
        auto current = manager.GetScissorRegion();
        if (!current.Valid()) current = Rml::Rectanglei::FromSize(manager.GetViewport());
        return current.Left() < previous.Left() || current.Top() < previous.Top() ||
            current.Right() > previous.Right() || current.Bottom() > previous.Bottom();
    }

    static void replay_mask(Rml::RenderManager& manager) {
        auto clips = manager.GetState().clip_mask_list;
        if (clips.empty()) return;
        // Native SetClipMask skips an unchanged list. Force replay after scissor expansion,
        // since some renderers only rasterized the existing stencil inside the old scissor.
        manager.DisableClipMask();
        manager.SetClipMask(std::move(clips));
    }

    static void set_state(Rml::RenderManager& manager, const Rml::RenderState& state) {
        const auto previous = manager.GetScissorRegion();
        const bool same_mask = manager.GetState().clip_mask_list == state.clip_mask_list;
        manager.SetState(state);
        if (same_mask && expands_scissor(manager, previous)) replay_mask(manager);
    }

    static bool layer_region_is_initialized(const RenderLayerScope& layer, Rml::Rectanglei region) {
        return !layer.handle ||
            (layer.cleared_region.Contains(region.TopLeft()) && layer.cleared_region.Contains(region.BottomRight()));
    }

    static int begin(RenderLayerStack* writer, const int64_t* filter_ids, size_t count, int blend, LayerMode layer_mode) noexcept {
        if (!writer || !writer->manager || (count && !filter_ids) || blend < 0 || blend > 1) return -1;
        try {
            auto& manager = *writer->manager;
            if (layer_mode == LayerMode::Alpha && (count || writer->layers.empty() ||
                writer->layers.back().mode != LayerMode::MaskedColor || writer->layers.back().source != manager.GetTopLayer()))
                return -1;
            const bool clear_full = layer_mode != LayerMode::Color;
            const auto viewport = manager.GetViewport();
            if (clear_full && (viewport.x <= 0 || viewport.y <= 0)) return 0;
            LayerFrame frame{{}, manager.GetState(), manager.GetTopLayer(), Rml::BlendMode(blend), writer->state_dirty};
            frame.mode = layer_mode;
            if (!writer->resources.append_filter_handles(manager, filter_ids, count, frame.filters))
                return -1;
            if (layer_mode == LayerMode::FilteredColor) {
                const auto output = Rml::Rectanglei::FromSize(viewport).IntersectIfValid(frame.state.scissor_region);
                RenderLayerScope destination;
                if (output.Width() <= 0 || output.Height() <= 0 || !supports_layer_compositing(manager) ||
                    !resolve_layer_scope(manager, 0, destination) || destination.handle != frame.destination ||
                    !layer_region_is_initialized(destination, output)) return 0;
            }
            writer->layers.push_back(std::move(frame));
            Rml::LayerHandle source;
            try {
                if (clear_full) manager.SetScissorRegion(Rml::Rectanglei::FromSize(viewport));
                source = manager.PushLayer();
            } catch (...) {
                if (clear_full && !restore_layer_state(writer, 0)) writer->state_dirty = true;
                writer->layers.pop_back();
                return -1;
            }
            if (!source) {
                // RmlUi records a stack entry even when the renderer returns its zero sentinel.
                const bool previous = std::exchange(discard_empty_custom_layer, true);
                const bool restored = !clear_full || restore_layer_state(writer, 0);
                const bool popped = end_layer(writer, 0);
                discard_empty_custom_layer = previous;
                return restored && popped ? 0 : -1;
            }
            writer->layers.back().source = source;
            if (clear_full && !restore_layer_state(writer, 0)) {
                end_layer(writer, 0);
                return -1;
            }
            if (layer_mode == LayerMode::FilteredColor) {
                // Filters may sample outside the output clip. Reject ambiguous handles
                // and pooled layers without a full clear before submitting geometry.
                RenderLayerScope input, parent;
                if (!resolve_layer_scope(manager, 0, input) || input.handle != source ||
                    !layer_region_is_initialized(input, Rml::Rectanglei::FromSize(viewport)) ||
                    !resolve_layer_scope(manager, 1, parent) || parent.handle != writer->layers.back().destination)
                    return end_layer(writer, 0) ? 0 : -1;
            }
            return 1;
        } catch (...) { return -1; }
    }

    static int restore_layer_state(RenderLayerStack* writer, int composite) noexcept {
        if (!writer || writer->layers.empty()) return 0;
        auto& frame = writer->layers.back();
        try {
            auto& manager = *writer->manager;
            set_state(manager, frame.state);
            if (composite && !frame.state.scissor_region.Valid()) {
                frame.synthetic_scissor = true;
                manager.SetScissorRegion(Rml::Rectanglei::FromSize(manager.GetViewport()));
            }
            return 1;
        } catch (...) {
            frame.restore_failed = true;
            return 0;
        }
    }

    static int end_layer(RenderLayerStack* writer, int composite) noexcept {
        if (!writer || writer->layers.empty()) return 0;
        const auto& frame = writer->layers.back();
        auto& manager = *writer->manager;
        int success = 1;
        try {
            if (composite && (frame.mode == LayerMode::Alpha ||
                (frame.mode == LayerMode::MaskedColor && !frame.captured_mask) ||
                (frame.mode == LayerMode::Backdrop && !frame.backdrop_ready)))
                success = 0;
            else if (composite)
                manager.CompositeLayers(manager.GetTopLayer(), frame.destination, frame.blend, frame.filters);
        } catch (...) { success = 0; }
        try { manager.PopLayer(); }
        catch (...) { success = 0; }
        if (frame.synthetic_scissor) {
            try { manager.SetScissorRegion(frame.state.scissor_region); }
            catch (...) { success = 0; }
        }
        writer->state_dirty = frame.state_dirty || frame.restore_failed || !success;
        writer->layers.pop_back();
        return success;
    }
};

} // namespace sharp
