#pragma once

#include <RmlUi/Core/ElementInstancer.h>
#include <RmlUi/Core/Factory.h>
#include "event.hpp"
#include "inner_markup_core.hpp"
#include "render_element_targets.hpp"
#include "render_manager_identity.hpp"
#include "render_layer_stack.hpp"
#include "manual_text.hpp"
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/PropertyIdSet.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/ElementUtilities.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <cstddef>
#include <cstring>
#include <deque>
#include <functional>
#include <optional>
#include <stdexcept>
#include <unordered_map>
#include <unordered_set>

namespace sharp {

struct ElementRenderStateData {
    int viewport_width, viewport_height;
    int has_scissor, x, y, width, height;
    int has_clip_mask;
    float transform[16];
    Rml::LayerHandle top_layer, next_layer;
};
static_assert(offsetof(ElementRenderStateData, top_layer) == 96);

struct ElementClipMaskData {
    int operation, has_transform;
    float offset_x, offset_y;
    float transform[16];
    const Rml::Vertex* vertices;
    size_t vertex_count;
    const int* indices;
    size_t index_count;
};
static_assert(offsetof(ElementClipMaskData, vertices) == 80);

struct ElementMeshWriter : RenderLayerStack {
    static int64_t capture_layer_texture(ElementMeshWriter* writer, int64_t manager_id) noexcept {
        try {
            if (!writer || !writer->manager) return -1;
            if (writer->layers.empty()) return 0;
            const auto& layer = writer->layers.back();
            return writer->resources.capture_layer_texture(*writer->manager, manager_id, layer.source, layer.state.scissor_region);
        } catch (...) { return -1; }
    }

    struct Entry { Rml::Geometry geometry; bool used; };
    using Cache = std::unordered_map<uint64_t, Entry>;
    using ReassertRendererState = std::function<bool(Rml::RenderManager&)>;

    Rml::Element& element;
    Cache& cache;
    const ReassertRendererState& reassert_renderer_state;
    Rml::RenderState initial_state;
    struct DrawingStateCheckpoint {
        Rml::RenderState state;
        size_t layer_depth;
        bool state_dirty;
    };
    std::vector<DrawingStateCheckpoint> state_checkpoints;
    struct SavedDrawingState {
        int64_t id;
        size_t layer_depth;
        Rml::LayerHandle target;
        Rml::Vector2i viewport;
        Rml::RenderState state;
    };
    std::vector<SavedDrawingState> saved_states;
    struct OwnedMask {
        Rml::Geometry geometry;
        std::optional<Rml::Matrix4f> transform;
    };
    // Both mask lists and saved layer states borrow addresses from this deque.
    std::deque<OwnedMask> masks;
    // The mask list and saved layer states borrow addresses from the inner vectors.
    std::deque<std::vector<Rml::Matrix4f>> retained_mask_transforms;
    bool used_retained_mask = false;

    struct RetainedMaskData {
        int64_t manager_id, geometry_id;
        int32_t operation, has_transform;
        float offset_x, offset_y;
        float transform[16];
    };
    static_assert(sizeof(RetainedMaskData) == 96);

    ElementMeshWriter(Rml::Element& element, Rml::RenderManager* manager, RenderManagerIdentity& resources, Cache& cache,
        const ReassertRendererState& reassert_renderer_state)
        : RenderLayerStack(manager, resources), element(element), cache(cache), reassert_renderer_state(reassert_renderer_state) {
        // The native clip geometry and transform pointers remain valid while the
        // synchronous callback runs: no DOM mutation or context re-entry is permitted.
        if (manager) initial_state = manager->GetState();
    }

    void restore_state() {
        if (!state_dirty) return;
        if (!state_checkpoints.empty() && state_checkpoints.back().layer_depth == layers.size()) {
            const auto& checkpoint = state_checkpoints.back();
            set_state(*manager, checkpoint.state);
            state_dirty = checkpoint.state_dirty;
        } else if (layers.empty()) {
            set_state(*manager, initial_state);
            state_dirty = false;
        } else {
            const auto& layer = layers.back();
            set_state(*manager, layer.state);
            state_dirty = layer.state_dirty;
        }
    }

    void finish_drawing_state() {
        state_checkpoints.clear();
        try { restore_state(); }
        catch (...) {
            if (used_retained_mask || !masks.empty()) {
                // Clear borrowed pointers before destroying temporary masks or returning to their owners.
                // RmlUi clears its list before it notifies the backend.
                try { manager->DisableClipMask(); }
                catch (...) {}
            }
            throw;
        }
    }

    static int begin_state_scope(ElementMeshWriter* writer) noexcept {
        if (!writer || !writer->manager) return 0;
        try {
            writer->state_checkpoints.push_back({writer->manager->GetState(), writer->layers.size(), writer->state_dirty});
            return 1;
        } catch (...) { return 0; }
    }

    static int end_state_scope(ElementMeshWriter* writer) noexcept {
        if (!writer || !writer->manager || writer->state_checkpoints.empty()) return 0;
        const auto& checkpoint = writer->state_checkpoints.back();
        int restored = 0;
        try {
            if (checkpoint.layer_depth == writer->layers.size()) {
                set_state(*writer->manager, checkpoint.state);
                writer->state_dirty = checkpoint.state_dirty;
                restored = 1;
            }
        } catch (...) {}
        // Leave the enclosing scope responsible for restoration if this one failed.
        if (!restored) writer->state_dirty = true;
        writer->state_checkpoints.pop_back();
        return restored;
    }

    static int capture_drawing_state(ElementMeshWriter* writer, int64_t id) noexcept {
        if (!writer || !writer->manager || id <= 0 ||
            (!writer->saved_states.empty() && id <= writer->saved_states.back().id)) return 0;
        try {
            auto& manager = *writer->manager;
            const auto& state = manager.GetState();
            const auto finite = [](const Rml::Matrix4f& matrix) {
                return std::all_of(matrix.data(), matrix.data() + 16, [](float value) { return std::isfinite(value); });
            };
            if (!finite(state.transform)) return 0;
            for (const auto& mask : state.clip_mask_list) {
                if (!mask.geometry || !*mask.geometry || !std::isfinite(mask.absolute_offset.x) ||
                    !std::isfinite(mask.absolute_offset.y) || (mask.transform && !finite(*mask.transform))) return 0;
            }
            // Same borrowing rules as a checkpoint. Preserve geometry identity, transform
            // pointers, and renderer-space offsets without copying vertices or rounding again.
            writer->saved_states.push_back({id, writer->layers.size(), manager.GetTopLayer(), manager.GetViewport(), state});
            return 1;
        } catch (...) { return 0; }
    }

    enum class DrawingStateFinish : int { Rollback, Commit, Reassert };

    static int finish_drawing_state_apply(ElementMeshWriter* writer, DrawingStateFinish action) noexcept {
        if (!writer || !writer->manager) return 0;
        auto& manager = *writer->manager;
        if (action == DrawingStateFinish::Reassert) {
            // A managed exception during rollback still advances the native cache. Reassert
            // its authoritative values once, without submitting any color or layer operations.
            writer->state_dirty = true;
            try {
                if (!writer->reassert_renderer_state(manager)) return 0;
                replay_mask(manager);
                return 1;
            } catch (...) { return 0; }
        }
        if (writer->state_checkpoints.empty()) return 0;
        if (action == DrawingStateFinish::Commit) {
            writer->state_checkpoints.pop_back();
            return 1;
        }
        // A failed mask draw may leave the renderer on a temporary transform even
        // when RmlUi has cached the old matrix again. Force a transition in that case.
        const auto& before = writer->state_checkpoints.back().state;
        if (manager.GetState().transform == before.transform) {
            for (const auto& mask : manager.GetState().clip_mask_list) {
                if ((mask.transform ? *mask.transform : Rml::Matrix4f::Identity()) == before.transform) continue;
                try { manager.SetTransform(mask.transform); }
                catch (...) {}
                break;
            }
        }
        // Rebuild the previous stencil even if replay failed on an unchanged list.
        try { manager.DisableClipMask(); }
        catch (...) {}
        return end_state_scope(writer);
    }

    static int apply_drawing_state(ElementMeshWriter* writer, int64_t id) noexcept {
        if (!writer || !writer->manager || id <= 0) return 0;
        const auto& states = writer->saved_states;
        const auto saved = std::lower_bound(states.begin(), states.end(), id,
            [](const SavedDrawingState& entry, int64_t value) { return entry.id < value; });
        if (saved == states.end() || saved->id != id || saved->layer_depth != writer->layers.size()) return 0;
        auto& manager = *writer->manager;
        RenderLayerScope layer;
        if (saved->viewport != manager.GetViewport() || saved->target != manager.GetTopLayer() ||
            !resolve_layer_scope(manager, 0, layer) || layer.handle != saved->target) return 0;
        const auto region = Rml::Rectanglei::FromSize(saved->viewport).IntersectIfValid(saved->state.scissor_region);
        if (region.Width() > 0 && region.Height() > 0 && !layer_region_is_initialized(layer, region)) return 0;

        // Managed renderer exceptions are captured by the trampoline. Keep the old
        // state until the managed caller confirms all the renderer callbacks succeeded.
        if (!begin_state_scope(writer)) return -1;
        try {
            writer->state_dirty = true;
            set_state(manager, saved->state);
            return 1;
        } catch (...) {
            finish_drawing_state_apply(writer, DrawingStateFinish::Rollback);
            return -1;
        }
    }

    static int replace_scissor(ElementMeshWriter* writer, int enabled, int x, int y, int width, int height) noexcept {
        if (!writer || !writer->manager || width < 0 || height < 0) return 0;
        try {
            auto& manager = *writer->manager;
            const auto previous = manager.GetScissorRegion();
            writer->state_dirty = true;
            if (!enabled) {
                manager.DisableScissorRegion();
            } else {
                const auto view = manager.GetViewport();
                const auto clamp = [](int64_t value, int limit) { return int(std::clamp<int64_t>(value, 0, std::max(0, limit))); };
                const auto region = Rml::Rectanglei::FromCorners(
                    {clamp(x, view.x), clamp(y, view.y)},
                    {clamp(int64_t(x) + width, view.x), clamp(int64_t(y) + height, view.y)});
                manager.SetScissorRegion(region);
            }
            if (expands_scissor(manager, previous)) replay_mask(manager);
            return 1;
        } catch (...) { return 0; }
    }

    static int apply_mask(ElementMeshWriter* writer, int operation, const Rml::Vertex* vertices, size_t count,
                          const int* indices, size_t index_count, float x, float y, const float* transform) noexcept {
        if (!writer || !writer->manager || operation < 0 || operation > int(Rml::ClipMaskOperation::Intersect) ||
            !vertices || count == 0 || !indices || index_count == 0 || index_count % 3 != 0)
            return 0;
        try {
            auto& manager = *writer->manager;
            const auto op = Rml::ClipMaskOperation(operation);
            Rml::ClipMaskGeometryList clips;
            if (op == Rml::ClipMaskOperation::Intersect) {
                clips = manager.GetState().clip_mask_list;
                if (clips.empty()) return 0;
            }

            const auto translation = writer->element.GetAbsoluteOffset(Rml::BoxArea::Content) + Rml::Vector2f(x, y);
            if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return 0;
            for (size_t i = 0; i < index_count; ++i)
                if (indices[i] < 0 || static_cast<size_t>(indices[i]) >= count) return 0;
            Rml::Mesh mesh;
            mesh.vertices.assign(vertices, vertices + count);
            mesh.indices.assign(indices, indices + index_count);
            auto geometry = manager.MakeGeometry(std::move(mesh));
            if (!geometry) return 0;

            auto& mask = writer->masks.emplace_back(OwnedMask{std::move(geometry), std::nullopt});
            if (transform) mask.transform.emplace(Rml::Matrix4f::FromColumnMajor(transform));
            clips.push_back({op, &mask.geometry, translation.Round(), mask.transform ? &*mask.transform : nullptr});
            writer->state_dirty = true;
            manager.SetClipMask(std::move(clips));
            return 1;
        } catch (...) { return 0; }
    }

    static int set_geometry_mask(ElementMeshWriter* writer, int64_t manager_id, int64_t geometry_id,
                                 int inverse, float x, float y) noexcept {
        if (!writer || !writer->manager) return 0;
        try {
            auto& manager = *writer->manager;
            auto* geometry = writer->resources.find_geometry(manager, manager_id, geometry_id);
            if (!geometry) return 0;
            const auto translation = writer->element.GetAbsoluteOffset(Rml::BoxArea::Content) + Rml::Vector2f(x, y);
            if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return 0;

            // The session guard prevents disposal and manager retirement while drawing borrows the mesh.
            writer->used_retained_mask = true;
            writer->state_dirty = true;
            const auto operation = inverse ? Rml::ClipMaskOperation::SetInverse : Rml::ClipMaskOperation::Set;
            manager.SetClipMask(operation, geometry, translation.Round());
            return 1;
        } catch (...) { return 0; }
    }

    static int set_geometry_masks(ElementMeshWriter* writer, const RetainedMaskData* masks, size_t count) noexcept {
        if (!writer || !writer->manager || (count && !masks)) return 0;
        try {
            auto& manager = *writer->manager;
            const auto origin = writer->element.GetAbsoluteOffset(Rml::BoxArea::Content);
            Rml::ClipMaskGeometryList clips;
            clips.reserve(count);
            std::vector<Rml::Matrix4f> transforms;

            for (size_t i = 0; i < count; ++i) {
                const auto& mask = masks[i];
                const auto operation = Rml::ClipMaskOperation(mask.operation);
                if (i == 0 ? (operation != Rml::ClipMaskOperation::Set && operation != Rml::ClipMaskOperation::SetInverse)
                           : operation != Rml::ClipMaskOperation::Intersect)
                    return 0;
                auto* geometry = writer->resources.find_geometry(manager, mask.manager_id, mask.geometry_id);
                const auto translation = origin + Rml::Vector2f(mask.offset_x, mask.offset_y);
                if (!geometry || !std::isfinite(translation.x) || !std::isfinite(translation.y)) return 0;

                const Rml::Matrix4f* transform = nullptr;
                if (mask.has_transform) {
                    if (transforms.empty()) transforms.reserve(count);
                    transform = &transforms.emplace_back(Rml::Matrix4f::FromColumnMajor(mask.transform));
                }
                clips.push_back({operation, geometry, translation.Round(), transform});
            }

            // Moving the vector preserves its element addresses until the drawing scope ends.
            if (!transforms.empty()) writer->retained_mask_transforms.push_back(std::move(transforms));
            writer->used_retained_mask |= !clips.empty();
            writer->state_dirty = true;
            manager.SetClipMask(std::move(clips));
            return 1;
        } catch (...) { return 0; }
    }

    static int disable_mask(ElementMeshWriter* writer) noexcept {
        if (!writer || !writer->manager) return 0;
        try {
            writer->state_dirty = true;
            writer->manager->DisableClipMask();
            return 1;
        } catch (...) { return 0; }
    }

    static int begin_layer(ElementMeshWriter* writer, const int64_t* filter_ids, size_t count, int blend, int mode) noexcept {
        if (mode < int(LayerMode::Color) || mode > int(LayerMode::Backdrop)) return -1;
        return RenderLayerStack::begin(writer, filter_ids, count, blend, LayerMode(mode));
    }

    static int restore_layer_state(ElementMeshWriter* writer, int composite) noexcept {
        return RenderLayerStack::restore_layer_state(writer, composite);
    }

    static int end_layer(ElementMeshWriter* writer, int composite) noexcept {
        // Reopening a layer at the same depth can also recycle its renderer handle.
        if (writer && !writer->layers.empty()) {
            while (!writer->saved_states.empty() && writer->saved_states.back().layer_depth == writer->layers.size())
                writer->saved_states.pop_back();
        }
        return RenderLayerStack::end_layer(writer, composite);
    }

    static int filter_current_layer(ElementMeshWriter* writer, const int64_t* filter_ids, size_t count) noexcept {
        if (!writer || !writer->manager || (count && !filter_ids)) return -1;
        if (writer->layers.empty()) return 0;
        try {
            auto& manager = *writer->manager;
            const auto& frame = writer->layers.back();
            const auto source = manager.GetTopLayer();
            if (!source || frame.source != source) return 0;
            const auto size = manager.GetViewport();
            if (size.x <= 0 || size.y <= 0) return 0;
            const auto viewport = Rml::Rectanglei::FromSize(size);
            // Filters can sample outside the current scissor. A pooled color layer
            // whose entry scissor covered only part of the viewport is unsafe to sample.
            if (frame.mode == LayerMode::Color && frame.state.scissor_region.Valid() && frame.state.scissor_region != viewport)
                return 0;

            const auto scissor = manager.GetScissorRegion();
            if (scissor.Valid() && (scissor.Width() <= 0 || scissor.Height() <= 0)) return 0;
            if (!count) return 1;
            Rml::FilterHandleList filters;
            if (!writer->resources.append_filter_handles(manager, filter_ids, count, filters)) return -1;

            // Match normal layer compositing, which supplies a concrete viewport scissor.
            const bool use_viewport = !scissor.Valid();
            if (use_viewport) {
                writer->state_dirty = true;
                manager.SetScissorRegion(viewport);
            }
            try { manager.CompositeLayers(source, source, Rml::BlendMode::Replace, filters); }
            catch (...) {
                if (use_viewport) manager.DisableScissorRegion();
                throw;
            }
            if (use_viewport) manager.DisableScissorRegion();
            return 1;
        } catch (...) { return -1; }
    }

    static int composite_layers(ElementMeshWriter* writer, int source_depth, int destination_depth,
                                const int64_t* filter_ids, size_t count, int blend) noexcept {
        if (!writer || !writer->manager || (count && !filter_ids) || source_depth < -1 || destination_depth < -1 ||
            blend < int(Rml::BlendMode::Blend) || blend > int(Rml::BlendMode::Replace)) return -1;
        try {
            auto& manager = *writer->manager;
            Rml::FilterHandleList filters;
            if (!writer->resources.append_filter_handles(manager, filter_ids, count, filters)) return -1;
            RenderLayerScope source, destination;
            if (!resolve_layer_scope(manager, source_depth, source) || !resolve_layer_scope(manager, destination_depth, destination))
                return 0;
            if (!source.handle && !destination.handle && !supports_layer_compositing(manager)) return 0;

            const auto view = manager.GetViewport();
            if (view.x <= 0 || view.y <= 0) return 0;
            const auto viewport = Rml::Rectanglei::FromSize(view);
            const auto scissor = manager.GetScissorRegion();
            const auto region = viewport.IntersectIfValid(scissor);
            if (region.Width() <= 0 || region.Height() <= 0) return 0;
            // A filter can sample outside the output scissor.
            if (!layer_region_is_initialized(source, count ? viewport : region) ||
                !layer_region_is_initialized(destination, region)) return 0;

            // Let the managed caller apply the concrete scissor and check for a renderer callback
            // error before retrying. It also restores a disabled scissor after the call.
            if (!scissor.Valid()) return 2;
            manager.CompositeLayers(source.handle, destination.handle, Rml::BlendMode(blend), filters);
            return 1;
        } catch (...) { return -1; }
    }

    static int capture_mask(ElementMeshWriter* writer) noexcept {
        if (!writer || !writer->manager || writer->layers.size() < 2) return -1;
        try {
            auto& manager = *writer->manager;
            auto& alpha = writer->layers.back();
            auto& content = writer->layers[writer->layers.size() - 2];
            if (alpha.mode != LayerMode::Alpha || content.mode != LayerMode::MaskedColor || content.captured_mask ||
                !alpha.source || alpha.source != manager.GetTopLayer() || alpha.destination != content.source)
                return -1;

            // Both layers started with a viewport-wide clear. The color in the alpha layer
            // already includes its draw-time clipping, so copy every pixel without stencil.
            writer->state_dirty = true;
            manager.DisableClipMask();
            manager.SetScissorRegion(Rml::Rectanglei::FromSize(manager.GetViewport()));
            auto mask = manager.SaveLayerAsMaskImage();
            if (!mask) return 0;
            mask.AddHandleTo(content.filters);
            content.captured_mask = std::move(mask);
            return 1;
        } catch (...) { return -1; }
    }

    static int begin_backdrop(ElementMeshWriter* writer, const int64_t* filter_ids, size_t count,
                              int use_parent, int x, int y, int width, int height) noexcept {
        if (!writer || !writer->manager || (count && !filter_ids) || width <= 0 || height <= 0 ||
            (use_parent != 0 && use_parent != 1))
            return -1;
        try {
            auto& manager = *writer->manager;
            const auto view = manager.GetViewport();
            if (view.x <= 0 || view.y <= 0) return 0;
            const auto viewport = Rml::Rectanglei::FromSize(view);
            const auto clamp = [](int64_t value, int limit) { return int(std::clamp<int64_t>(value, 0, limit)); };
            const auto region = Rml::Rectanglei::FromCorners(
                {clamp(x, view.x), clamp(y, view.y)},
                {clamp(int64_t(x) + width, view.x), clamp(int64_t(y) + height, view.y)});
            if (region.Width() <= 0 || region.Height() <= 0) return 0;

            const auto current = manager.GetTopLayer();
            if (use_parent && !current) return 0;
            const auto source = use_parent ? manager.GetNextLayer() : current;
            if (source) {
                const auto own = std::find_if(writer->layers.begin(), writer->layers.end(),
                    [source](const LayerFrame& layer) { return layer.source == source; });
                // Backend filters can sample beyond the read rectangle. Only sample a pooled
                // offscreen layer whose entire viewport is known to have been cleared.
                if (own == writer->layers.end() || (own->mode == LayerMode::Color &&
                    own->state.scissor_region.Valid() && own->state.scissor_region != viewport))
                    return 0;
            }

            const auto started = begin_layer(writer, filter_ids, count, int(Rml::BlendMode::Blend), int(LayerMode::Backdrop));
            if (started <= 0) return started;
            auto& layer = writer->layers.back();
            layer.backdrop_source = source;
            try {
                writer->state_dirty = true;
                manager.DisableClipMask();
                manager.SetScissorRegion(region);
            } catch (...) {
                restore_layer_state(writer, 0);
                end_layer(writer, 0);
                return -1;
            }
            return 1;
        } catch (...) { return -1; }
    }

    static int draw_backdrop(ElementMeshWriter* writer) noexcept {
        if (!writer || !writer->manager || writer->layers.empty()) return 0;
        auto& layer = writer->layers.back();
        auto& manager = *writer->manager;
        if (layer.mode != LayerMode::Backdrop || layer.backdrop_ready ||
            !layer.source || layer.source != manager.GetTopLayer()) return 0;
        try {
            manager.CompositeLayers(layer.backdrop_source, layer.source, Rml::BlendMode::Blend, layer.filters);
            layer.filters.clear();
            layer.backdrop_ready = true;
            return 1;
        } catch (...) { return 0; }
    }

    static bool read_clip_mask(const Rml::ClipMaskGeometry& mask, ElementClipMaskData& result) {
        if (!mask.geometry || !*mask.geometry) return false;
        const auto& mesh = mask.geometry->GetMesh();
        result = {int(mask.operation), mask.transform != nullptr, mask.absolute_offset.x, mask.absolute_offset.y, {},
            mesh.vertices.data(), mesh.vertices.size(), mesh.indices.data(), mesh.indices.size()};
        if (mask.transform) {
            const auto column_major = Rml::ColumnMajorMatrix4f(*mask.transform);
            std::memcpy(result.transform, column_major.data(), sizeof(result.transform));
        }
        return true;
    }

    static int read_active_clip_mask(const ElementMeshWriter* writer, size_t index, ElementClipMaskData* result) noexcept {
        if (!writer || !writer->manager || !result) return -1;
        const auto& masks = writer->manager->GetState().clip_mask_list;
        if (index >= masks.size()) return 0;
        // The managed caller copies the mesh spans before making any other draw operation.
        return read_clip_mask(masks[index], *result) ? 1 : -1;
    }

    static int read_state(ElementMeshWriter* writer, ElementRenderStateData* result) noexcept {
        if (!writer || !writer->manager || !result) return 0;
        const auto size = writer->manager->GetViewport();
        const auto& state = writer->manager->GetState();
        const auto region = state.scissor_region;
        const auto top_layer = writer->manager->GetTopLayer();
        // Zero is reserved for the base layer. GetNextLayer asserts if an offscreen layer was never pushed.
        const auto next_layer = top_layer ? writer->manager->GetNextLayer() : Rml::LayerHandle{};
        *result = {size.x, size.y, region.Valid(), region.Left(), region.Top(), region.Width(), region.Height(),
            !state.clip_mask_list.empty(), {}, top_layer, next_layer};
        const auto column_major = Rml::ColumnMajorMatrix4f(state.transform);
        std::memcpy(result->transform, column_major.data(), sizeof(result->transform));
        return 1;
    }

    static int intersect_scissor(ElementMeshWriter* writer, int x, int y, int width, int height) noexcept {
        if (!writer || !writer->manager || width < 0 || height < 0) return 0;
        try {
            auto& manager = *writer->manager;
            const auto viewport = Rml::Rectanglei::FromSize(manager.GetViewport());
            const auto current = viewport.IntersectIfValid(manager.GetScissorRegion());
            const auto clamp = [](int64_t value, int lower, int upper) { return int(std::clamp<int64_t>(value, lower, upper)); };
            const auto requested = Rml::Rectanglei::FromCorners(
                {clamp(x, current.Left(), current.Right()), clamp(y, current.Top(), current.Bottom())},
                {clamp(int64_t(x) + width, current.Left(), current.Right()), clamp(int64_t(y) + height, current.Top(), current.Bottom())});
            writer->state_dirty = true;
            manager.SetScissorRegion(requested);
            return 1;
        } catch (...) { return 0; }
    }

    static int set_transform(ElementMeshWriter* writer, const float* values) noexcept {
        if (!writer || !writer->manager || !values) return 0;
        try {
            const auto matrix = Rml::Matrix4f::FromColumnMajor(values);
            writer->state_dirty = true;
            writer->manager->SetTransform(&matrix);
            return 1;
        } catch (...) { return 0; }
    }

    Rml::Element* drawing_ancestor(int depth) const {
        if (!manager || depth < 0) return nullptr;
        auto* document = element.GetOwnerDocument();
        if (!document) return nullptr;
        auto* ancestor = &element;
        while (depth-- > 0) {
            if (ancestor == document) return nullptr;
            ancestor = ancestor->GetParentNode();
            if (!ancestor) return nullptr;
        }
        // Only current/already entered ancestors in this document are exposed.
        // Another element may not yet have refreshed its native render transform.
        return ancestor->GetRenderManager() == manager ? ancestor : nullptr;
    }

    Rml::Element* drawing_target(int64_t id) const {
        if (!manager || id <= 0) return nullptr;
        auto* target = find_rendered_element(id);
        if (!target || !target->GetOwnerDocument() || !target->GetContext() ||
            target->GetContext() != element.GetContext() || target->GetRenderManager() != manager)
            return nullptr;
        return target;
    }

    static int apply_element_clip(ElementMeshWriter* writer, int depth, int force_self) noexcept {
        if (!writer) return 0;
        try {
            auto* target = writer->drawing_ancestor(depth);
            if (!target) return 0;
            auto& manager = *writer->manager;
            const auto previous = manager.GetScissorRegion();
            const auto previous_mask = previous.Valid() ? manager.GetState().clip_mask_list : Rml::ClipMaskGeometryList{};
            writer->state_dirty = true;
            if (!Rml::ElementUtilities::SetClippingRegion(target, force_self != 0)) return 0;
            if (expands_scissor(manager, previous) && previous_mask == manager.GetState().clip_mask_list)
                replay_mask(manager);
            return 1;
        } catch (...) { return -1; }
    }

    static int apply_element_transform(ElementMeshWriter* writer, int depth) noexcept {
        if (!writer) return 0;
        try {
            auto* target = writer->drawing_ancestor(depth);
            if (!target) return 0;
            writer->state_dirty = true;
            return Rml::ElementUtilities::ApplyTransform(*target) ? 1 : 0;
        } catch (...) { return -1; }
    }

    static int apply_target_clip(ElementMeshWriter* writer, int64_t id, int force_self) noexcept {
        if (!writer) return 0;
        try {
            auto* target = writer->drawing_target(id);
            if (!target) return 0;
            auto& manager = *writer->manager;
            RenderLayerScope layer;
            if (!resolve_layer_scope(manager, 0, layer)) return 0;

            auto scissor = Rml::Rectanglei::MakeInvalid();
            Rml::ClipMaskGeometryList masks;
            Rml::ElementUtilities::GetClippingRegion(target, scissor, &masks, force_self != 0);
            // A pooled offscreen target was only cleared within its push-time scissor.
            if (layer.handle) scissor = layer.cleared_region.IntersectIfValid(scissor);
            const auto previous = manager.GetScissorRegion();
            const bool same_masks = masks == manager.GetState().clip_mask_list;
            writer->state_dirty = true;
            manager.SetScissorRegion(scissor);
            manager.SetClipMask(std::move(masks));
            if (same_masks && expands_scissor(manager, previous)) replay_mask(manager);
            return 1;
        } catch (...) { return -1; }
    }

    static int apply_target_transform(ElementMeshWriter* writer, int64_t id) noexcept {
        if (!writer) return 0;
        try {
            auto* target = writer->drawing_target(id);
            if (!target) return 0;
            writer->state_dirty = true;
            return Rml::ElementUtilities::ApplyTransform(*target) ? 1 : 0;
        } catch (...) { return -1; }
    }

    static int query_target_clip(const ElementMeshWriter* writer, int64_t id, int force_self,
        std::array<int32_t, 4>* scissor, void* destination, int (*visit)(void*, const ElementClipMaskData*)) noexcept {
        try {
            auto* target = writer ? writer->drawing_target(id) : nullptr;
            if (!target) return 0;
            auto region = Rml::Rectanglei::MakeInvalid();
            Rml::ClipMaskGeometryList masks;
            const bool has_scissor = Rml::ElementUtilities::GetClippingRegion(target, region, &masks, force_self != 0);
            if (has_scissor) *scissor = {region.Left(), region.Top(), region.Width(), region.Height()};
            for (const auto& mask : masks) {
                ElementClipMaskData data;
                if (!read_clip_mask(mask, data) || !visit(destination, &data)) return -1;
            }
            // A transformed clip can have masks even when RmlUi reports no scissor.
            return has_scissor ? 2 : 1;
        } catch (...) { return -1; }
    }

    static int reset_state(ElementMeshWriter* writer) noexcept {
        if (!writer || !writer->manager) return 0;
        try { writer->restore_state(); return 1; }
        catch (...) { return 0; }
    }

    static int draw_mesh(ElementMeshWriter* writer, uint64_t id, const Rml::Vertex* vertices, size_t count,
                         const int* indices, size_t index_count, const char* source, size_t length,
                         const Rml::CompiledShader& shader, Rml::Texture texture = {}) noexcept {
        try {
            if (!writer || !writer->manager) return 0;
            auto& element = writer->element;
            auto& manager = *writer->manager;
            if (length) {
                if (!source) return 0;
                auto* document = element.GetOwnerDocument();
                texture = manager.LoadTexture(Rml::String(source, length), document ? document->GetSourceURL() : "");
                const auto dimensions = texture.GetDimensions();
                if (dimensions.x <= 0 || dimensions.y <= 0) return 0;
            }

            const auto offset = element.GetAbsoluteOffset(Rml::BoxArea::Content);
            auto& cache = writer->cache;
            if (const auto it = cache.find(id); it != cache.end()) {
                it->second.used = true;
                it->second.geometry.Render(offset, texture, shader);
                return 1;
            }

            if (!vertices || count == 0 || !indices || index_count == 0 || index_count % 3 != 0) return 0;
            for (size_t i = 0; i < index_count; ++i)
                if (indices[i] < 0 || static_cast<size_t>(indices[i]) >= count) return 0;
            Rml::Mesh mesh;
            mesh.vertices.assign(vertices, vertices + count);
            mesh.indices.assign(indices, indices + index_count);
            auto geometry = manager.MakeGeometry(std::move(mesh));
            if (!geometry) return 0;
            if (id == 0) {
                geometry.Render(offset, texture, shader);
            } else {
                auto& entry = cache.emplace(id, Entry{std::move(geometry), true}).first->second;
                entry.geometry.Render(offset, texture, shader);
            }
            return 1;
        } catch (...) { return 0; }
    }

    static int draw(ElementMeshWriter* writer, uint64_t id, const Rml::Vertex* vertices, size_t count,
                    const int* indices, size_t index_count, const char* source, size_t length) noexcept {
        return draw_mesh(writer, id, vertices, count, indices, index_count, source, length, {});
    }

    static int draw_shader(ElementMeshWriter* writer, int64_t shader_id, uint64_t id, const Rml::Vertex* vertices, size_t count,
                           const int* indices, size_t index_count, const char* source, size_t length) noexcept {
        try {
            if (!writer || !writer->manager) return 0;
            const auto* shader = writer->resources.find_shader(*writer->manager, shader_id);
            return shader && draw_mesh(writer, id, vertices, count, indices, index_count, source, length, *shader);
        } catch (...) { return 0; }
    }

    static int draw_callback_texture(ElementMeshWriter* writer, int64_t manager_id, int64_t texture_id, uint64_t mesh_id,
                                     const Rml::Vertex* vertices, size_t count, const int* indices, size_t index_count) noexcept {
        try {
            if (!writer || !writer->manager) return -1;
            const auto texture = writer->resources.find_callback_texture(*writer->manager, manager_id, texture_id);
            if (!texture) return -1;
            const auto size = texture.GetDimensions();
            if (size.x <= 0 || size.y <= 0) return 0;
            // Only Geometry is cached. Resolve the borrowed Texture again on every draw.
            return draw_mesh(writer, mesh_id, vertices, count, indices, index_count, nullptr, 0, {}, texture) ? 1 : -1;
        } catch (...) { return -1; }
    }

    static int draw_manager_geometry(ElementMeshWriter* writer, int64_t manager_id, int64_t geometry_id, int64_t shader_id,
                                     int64_t texture_manager_id, int64_t texture_id, const char* source, size_t length,
                                     const char* definition, size_t definition_length, float x, float y) noexcept {
        try {
            const bool file_view = texture_manager_id && !texture_id;
            if (!writer || !writer->manager || (length && !source) || (length && texture_id) ||
                (definition_length && (!definition || !file_view)) || (file_view && !length))
                return -1;
            const auto translation = writer->element.GetAbsoluteOffset(Rml::BoxArea::Content) + Rml::Vector2f(x, y);
            if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return -1;
            auto& manager = *writer->manager;
            const auto* geometry = writer->resources.find_geometry(manager, manager_id, geometry_id);
            if (!geometry) return -1;
            const Rml::CompiledShader no_shader;
            const auto* shader = shader_id ? writer->resources.find_shader(manager, shader_id) : &no_shader;
            if (!shader) return -1;

            Rml::Texture texture;
            if (texture_id) {
                texture = writer->resources.find_callback_texture(manager, texture_manager_id, texture_id);
                if (!texture) return -1;
            } else if (length) {
                auto* system = dynamic_cast<System*>(Rml::GetSystemInterface());
                if (!system) return -1;
                Rml::String declaration_source;
                if (file_view) {
                    if (definition_length) declaration_source.assign(definition, definition_length);
                } else if (auto* document = writer->element.GetOwnerDocument()) {
                    declaration_source = document->GetSourceURL();
                }
                texture = writer->resources.texture(*system, manager, file_view ? texture_manager_id : manager_id,
                    Rml::String(source, length), declaration_source);
                if (!texture) return file_view ? 0 : -1;
            }
            if (texture) {
                const auto dimensions = texture.GetDimensions();
                if (dimensions.x <= 0 || dimensions.y <= 0) return texture_manager_id ? 0 : -1;
            }
            geometry->Render(translation, texture, *shader);
            return 1;
        } catch (...) { return -1; }
    }

    static int draw_text(ElementMeshWriter* writer, const char* text, size_t text_size,
                         const char* family, size_t family_size, int size, int style, int weight,
                         const char* language, size_t language_size, int direction, int kerning, float spacing,
                         float x, float y, const Rml::Colourb* color, float opacity, int use_element_effects,
                         int* advance) noexcept {
        if (!writer || !writer->manager) return -1;
        return draw_manual_text(writer->element, *writer->manager, text, text_size, family, family_size,
            size, style, weight, language, language_size, direction, kerning, spacing, x, y, *color,
            opacity, use_element_effects != 0, *advance);
    }
};

struct ElementRenderOperations {
    decltype(&ElementMeshWriter::read_state) read_state;
    decltype(&ElementMeshWriter::intersect_scissor) intersect_scissor;
    decltype(&ElementMeshWriter::set_transform) set_transform;
    decltype(&ElementMeshWriter::reset_state) reset_state;
    decltype(&ElementMeshWriter::apply_element_clip) apply_element_clip;
    decltype(&ElementMeshWriter::apply_element_transform) apply_element_transform;
    decltype(&ElementMeshWriter::begin_layer) begin_layer;
    decltype(&ElementMeshWriter::restore_layer_state) restore_layer_state;
    decltype(&ElementMeshWriter::end_layer) end_layer;
    decltype(&ElementMeshWriter::draw_shader) draw_shader;
    decltype(&ElementMeshWriter::draw_callback_texture) draw_callback_texture;
    decltype(&ElementMeshWriter::replace_scissor) replace_scissor;
    decltype(&ElementMeshWriter::apply_mask) apply_mask;
    decltype(&ElementMeshWriter::disable_mask) disable_mask;
    decltype(&ElementMeshWriter::capture_layer_texture) capture_layer_texture;
    decltype(&ElementMeshWriter::capture_mask) capture_mask;
    decltype(&ElementMeshWriter::draw_manager_geometry) draw_manager_geometry;
    decltype(&ElementMeshWriter::begin_backdrop) begin_backdrop;
    decltype(&ElementMeshWriter::draw_backdrop) draw_backdrop;
    decltype(&ElementMeshWriter::set_geometry_mask) set_geometry_mask;
    decltype(&ElementMeshWriter::set_geometry_masks) set_geometry_masks;
    decltype(&ElementMeshWriter::filter_current_layer) filter_current_layer;
    decltype(&ElementMeshWriter::begin_state_scope) begin_state_scope;
    decltype(&ElementMeshWriter::end_state_scope) end_state_scope;
    decltype(&ElementMeshWriter::read_active_clip_mask) read_active_clip_mask;
    decltype(&ElementMeshWriter::composite_layers) composite_layers;
    decltype(&ElementMeshWriter::apply_target_clip) apply_target_clip;
    decltype(&ElementMeshWriter::apply_target_transform) apply_target_transform;
    decltype(&ElementMeshWriter::draw_text) draw_text;
    decltype(&ElementMeshWriter::query_target_clip) query_target_clip;
    decltype(&ElementMeshWriter::capture_drawing_state) capture_drawing_state;
    decltype(&ElementMeshWriter::apply_drawing_state) apply_drawing_state;
    decltype(&ElementMeshWriter::finish_drawing_state_apply) finish_drawing_state_apply;
};

// All pointers are borrowed for a single call. The native instancer that
// allocates ManagedElement also deletes it; only managed instance tokens cross the ABI.
struct ElementCallbacks {
    int64_t (*create)(int64_t, const char*, const char*, const char*, const VariantData*, size_t);
    int64_t (*create_with_script)(int64_t, const char*, const char*, const char*, const VariantData*, size_t, int32_t*);
    void (*release)(int64_t);
    void (*notify)(int64_t, int32_t, const void*, size_t);
    int (*intrinsic)(int64_t, float*, float*, float*);
    void (*default_action)(int64_t, const EventData*);
    void (*render)(int64_t, float, float, ElementMeshWriter*, decltype(&ElementMeshWriter::draw), const ElementRenderOperations*);
    int (*baseline)(int64_t, float*);
    int (*hit_test)(int64_t, float, float, float, float);
    ElementMeshWriter::ReassertRendererState reassert_renderer_state;
};

enum class ElementNotification : int32_t {
    Update, Layout, Resize, DpRatioChange, StyleSheetChange, AttributesChanged,
    PropertiesChanged, PseudoClassChanged, ChildAdded, ChildRemoved, DefaultActionPolicy, GetInnerMarkup, SetInnerMarkup
};

enum class CustomElementFeatures : int32_t { ScriptObject = 1, DefaultActionPolicy = 2, InnerMarkup = 4 };
enum class ElementMarkupResult : int32_t { Failed = -1, UseNative, Handled };
struct ElementMarkupRead {
    void* destination;
    int (*write)(void*, const char*, size_t);
    ElementMarkupResult* result;
};
struct ElementMarkupWrite {
    const char* text;
    size_t length;
    ElementMarkupResult* result;
};
struct ElementDefaultActionData { const EventData* event; int32_t* run_base; };
struct ElementPseudoClassData { const char* name; int32_t enabled; };
struct ElementChildData { const char* tag; const char* id; int32_t depth; };

class ManagedElement final : public Rml::Element {
    const ElementCallbacks& cb;
    const int64_t token;
    const Rml::String& instancer_name;
    const Rml::ElementInstancer& owner_instancer;
    const int32_t features;
    mutable unsigned char script_marker = 0;
    std::unordered_set<ManagedElement*>& instances;
    RenderManagerIdentity& resources;
    ElementMeshWriter::Cache geometry;
    Rml::RenderManager* geometry_manager = nullptr;

    void notify(ElementNotification kind, const void* values = nullptr, size_t count = 0) const {
        cb.notify(token, static_cast<int32_t>(kind), values, count);
    }

    void notify_child(ElementNotification kind, Rml::Element& child) const {
        int32_t depth = 0;
        for (auto* ancestor = &child; ancestor != this; ancestor = ancestor->GetParentNode()) ++depth;
        const ElementChildData data{child.GetTagName().c_str(), child.GetId().c_str(), depth};
        notify(kind, &data, 1);
    }

public:
    ManagedElement(const Rml::String& tag, const ElementCallbacks& cb, int64_t token,
        const Rml::String& instancer_name, const Rml::ElementInstancer& owner_instancer, int32_t features,
        std::unordered_set<ManagedElement*>& instances, RenderManagerIdentity& resources)
        : Rml::Element(tag), cb(cb), token(token), instancer_name(instancer_name), owner_instancer(owner_instancer),
          features(features),
          instances(instances), resources(resources) { instances.insert(this); }

    const Rml::String& get_instancer_name() const { return instancer_name; }
    bool has_active_instancer() const { return Rml::Factory::GetElementInstancer(instancer_name) == &owner_instancer; }
    ~ManagedElement() override {
        clear_geometry();
        instances.erase(this);
        cb.release(token);
    }

    Rml::ScriptObject GetScriptObject() const override {
        return (features & int32_t(CustomElementFeatures::ScriptObject)) ? &script_marker : nullptr;
    }

    int64_t script_object_token() const {
        // Only recognize our own marker. Nothing reads through a ScriptObject pointer.
        return GetScriptObject() == &script_marker ? token : 0;
    }

    void invalidate_layout() { Rml::Element::DirtyLayout(); }

    void clear_geometry() {
        geometry.clear();
        geometry_manager = nullptr;
    }

    void release_orphaned_geometry() {
        if (geometry_manager && GetRenderManager() != geometry_manager) clear_geometry();
    }

    float GetBaseline() const override {
        float value = 0.f;
        if (cb.baseline && cb.baseline(token, &value) && std::isfinite(value))
            return value;
        return Rml::Element::GetBaseline();
    }

    bool IsPointWithinElement(Rml::Vector2f point) override {
        if (cb.hit_test) {
            const auto position = point - GetAbsoluteOffset(Rml::BoxArea::Border);
            const auto size = GetBox().GetSize(Rml::BoxArea::Border);
            const int result = cb.hit_test(token, position.x, position.y, size.x, size.y);
            if (result != 0) return result > 0;
        }
        return Rml::Element::IsPointWithinElement(point);
    }

    bool GetIntrinsicDimensions(Rml::Vector2f& dimensions, float& ratio) override {
        float width = -1.f, height = -1.f, aspect = -1.f;
        if (!cb.intrinsic(token, &width, &height, &aspect)) return false;
        dimensions = {width, height};
        ratio = aspect;
        return true;
    }

    void GetInnerRML(Rml::String& content) const override {
        if (features & int32_t(CustomElementFeatures::InnerMarkup)) {
            ElementMarkupResult result = ElementMarkupResult::Failed;
            const ElementMarkupRead data{&content, [](void* destination, const char* text, size_t length) noexcept {
                try {
                    if (length) static_cast<Rml::String*>(destination)->append(text, length);
                    return 1;
                } catch (...) { return 0; }
            }, &result};
            notify(ElementNotification::GetInnerMarkup, &data, 1);
            if (result == ElementMarkupResult::Failed) report_inner_markup_failure(nullptr);
            if (result != ElementMarkupResult::UseNative) return;
        }
        Rml::Element::GetInnerRML(content);
    }

    void SetInnerRML(const Rml::String& content) override {
        if (features & int32_t(CustomElementFeatures::InnerMarkup)) {
            ElementMarkupResult result = ElementMarkupResult::Failed;
            const ElementMarkupWrite data{content.data(), content.size(), &result};
            notify(ElementNotification::SetInnerMarkup, &data, 1);
            if (result == ElementMarkupResult::Failed) report_inner_markup_failure(this);
            if (result != ElementMarkupResult::UseNative) return;
        }
        Rml::Element::SetInnerRML(content);
    }

    void ProcessDefaultAction(Rml::Event& event) override {
        int32_t run_base = 1;
        if (features & int32_t(CustomElementFeatures::DefaultActionPolicy)) {
            visit_event(event, [&](const EventData* data) {
                // Both pointers live only through notify. A throwing policy leaves the native default intact.
                const ElementDefaultActionData decision{data, &run_base};
                notify(ElementNotification::DefaultActionPolicy, &decision, 1);
                return 0;
            });
        }
        if (run_base) Rml::Element::ProcessDefaultAction(event);
        visit_event(event, [this](const EventData* data) {
            cb.default_action(token, data);
            return 0;
        });
    }

protected:
    void OnUpdate() override { Rml::Element::OnUpdate(); notify(ElementNotification::Update); }
    void OnLayout() override { Rml::Element::OnLayout(); notify(ElementNotification::Layout); }
    void OnResize() override { Rml::Element::OnResize(); notify(ElementNotification::Resize); }
    void OnRender() override {
        Rml::Element::OnRender();
        const auto size = GetBox().GetSize(Rml::BoxArea::Content);
        auto* manager = GetRenderManager();
        if (manager != geometry_manager) {
            geometry.clear();
            geometry_manager = manager;
        }
        for (auto& entry : geometry) entry.second.used = false;
        ElementMeshWriter writer{*this, manager, resources, geometry, cb.reassert_renderer_state};
        static constexpr ElementRenderOperations operations{ElementMeshWriter::read_state, ElementMeshWriter::intersect_scissor,
            ElementMeshWriter::set_transform, ElementMeshWriter::reset_state,
            ElementMeshWriter::apply_element_clip, ElementMeshWriter::apply_element_transform,
            ElementMeshWriter::begin_layer, ElementMeshWriter::restore_layer_state, ElementMeshWriter::end_layer,
            ElementMeshWriter::draw_shader, ElementMeshWriter::draw_callback_texture,
            ElementMeshWriter::replace_scissor, ElementMeshWriter::apply_mask, ElementMeshWriter::disable_mask,
            ElementMeshWriter::capture_layer_texture, ElementMeshWriter::capture_mask,
            ElementMeshWriter::draw_manager_geometry, ElementMeshWriter::begin_backdrop, ElementMeshWriter::draw_backdrop,
            ElementMeshWriter::set_geometry_mask, ElementMeshWriter::set_geometry_masks,
            ElementMeshWriter::filter_current_layer, ElementMeshWriter::begin_state_scope, ElementMeshWriter::end_state_scope,
            ElementMeshWriter::read_active_clip_mask, ElementMeshWriter::composite_layers,
            ElementMeshWriter::apply_target_clip, ElementMeshWriter::apply_target_transform, ElementMeshWriter::draw_text,
            ElementMeshWriter::query_target_clip, ElementMeshWriter::capture_drawing_state,
            ElementMeshWriter::apply_drawing_state, ElementMeshWriter::finish_drawing_state_apply};
        cb.render(token, size.x, size.y, &writer, ElementMeshWriter::draw, &operations);
        // The managed trampoline captures callback errors before returning across the ABI.
        while (!writer.layers.empty()) {
            ElementMeshWriter::restore_layer_state(&writer, 0);
            ElementMeshWriter::end_layer(&writer, 0);
        }
        writer.finish_drawing_state();
        for (auto it = geometry.begin(); it != geometry.end();) {
            if (it->second.used) ++it;
            else it = geometry.erase(it);
        }
    }
    void OnDpRatioChange() override { Rml::Element::OnDpRatioChange(); notify(ElementNotification::DpRatioChange); }
    void OnStyleSheetChange() override { Rml::Element::OnStyleSheetChange(); notify(ElementNotification::StyleSheetChange); }
    void OnAttributeChange(const Rml::ElementAttributes& changed) override {
        Rml::Element::OnAttributeChange(changed);
        const auto values = named_values(changed);
        notify(ElementNotification::AttributesChanged, values.data(), values.size());
    }
    void OnPropertyChange(const Rml::PropertyIdSet& changed) override {
        Rml::Element::OnPropertyChange(changed);
        std::array<uint8_t, size_t(Rml::PropertyId::MaxNumIds)> ids;
        size_t count = 0;
        for (auto id : changed) ids[count++] = static_cast<uint8_t>(id);
        notify(ElementNotification::PropertiesChanged, ids.data(), count);
    }
    void OnPseudoClassChange(const Rml::String& name, bool enabled) override {
        Rml::Element::OnPseudoClassChange(name, enabled);
        const ElementPseudoClassData data{name.c_str(), enabled};
        notify(ElementNotification::PseudoClassChanged, &data, 1);
    }
    void OnChildAdd(Rml::Element* child) override {
        Rml::Element::OnChildAdd(child);
        notify_child(ElementNotification::ChildAdded, *child);
    }
    void OnChildRemove(Rml::Element* child) override {
        Rml::Element::OnChildRemove(child);
        if (child == this) clear_geometry();
        notify_child(ElementNotification::ChildRemoved, *child);
    }
};

class ManagedElementInstancer final : public Rml::ElementInstancer {
    const Rml::String name;
    const int64_t factory;
    const ElementCallbacks cb;
    std::unordered_set<ManagedElement*> instances;
    RenderManagerIdentity& resources;

public:
    ManagedElementInstancer(const Rml::String& name, int64_t factory, ElementCallbacks cb, RenderManagerIdentity& resources)
        : name(name), factory(factory), cb(cb), resources(resources) {
        if (factory <= 0 || (!cb.create && !cb.create_with_script) || !cb.release || !cb.notify ||
            !cb.intrinsic || !cb.default_action || !cb.render)
            throw std::invalid_argument("Invalid managed element instancer callbacks.");
    }

    Rml::ElementPtr InstanceElement(Rml::Element* parent, const Rml::String& tag,
                                      const Rml::XMLAttributes& attributes) override {
        const auto values = named_values(attributes);
        const char* parent_tag = parent ? parent->GetTagName().c_str() : nullptr;
        const char* parent_id = parent ? parent->GetId().c_str() : nullptr;
        int32_t features = 0;
        const auto instance = cb.create_with_script
            ? cb.create_with_script(factory, tag.c_str(), parent_tag, parent_id, values.data(), values.size(), &features)
            : cb.create(factory, tag.c_str(), parent_tag, parent_id, values.data(), values.size());
        if (instance <= 0) return nullptr;

        try {
            return Rml::ElementPtr(new ManagedElement(tag, cb, instance, name, *this, features, instances, resources));
        } catch (...) {
            cb.release(instance);
            throw;
        }
    }

    void release_orphaned_geometry() {
        for (auto* element : instances) element->release_orphaned_geometry();
    }

    void ReleaseElement(Rml::Element* element) override { delete element; }
};

inline bool has_element_instancer(const Rml::String& tag) {
    auto* registered = Rml::Factory::GetElementInstancer(tag);
    return registered && (tag == "*" || registered != Rml::Factory::GetElementInstancer("*"));
}

} // namespace sharp
