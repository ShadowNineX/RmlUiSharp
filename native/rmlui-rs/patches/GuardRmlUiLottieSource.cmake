function(sharp_guard_rmlui_lottie_source source output)
    sharp_read_pinned_rmlui_source("${source}"
        "4a3a4cfd16581ee71f0a8944df7e807e5c0280fc4315e8c8fd0403bff9e0808f" lottie)
    string(REPLACE [=[animation = rlottie::Animation::loadFromData(std::move(json_data), path, directory);]=]
        [=[// The file interface may return different data for the same path.
	animation = rlottie::Animation::loadFromData(std::move(json_data), path, directory, false);]=]
        lottie "${lottie}")
    string(REPLACE [=[#include <cmath>]=] [=[#include <cmath>
#include <limits>]=] lottie "${lottie}")
    string(REPLACE [=[RMLUI_RTTI_Define(ElementLottie)]=] [=[static double GetLottieLoopPosition(double elapsed, double duration)
{
	if (elapsed <= 0.0 || duration <= 0.0 || !std::isfinite(elapsed) || !std::isfinite(duration))
		return 0.0;
	const double progress = elapsed / duration;
	double complete_loops;
	return std::isfinite(progress) ? std::modf(progress, &complete_loops) : 0.0;
}

RMLUI_RTTI_Define(ElementLottie)]=] lottie "${lottie}")
    string(REPLACE [=[	const auto t = GetSystemInterface()->GetElapsedTime();

	if (time_animation_start < 0.0)]=] [=[	const auto t = GetSystemInterface()->GetElapsedTime();
	if (!std::isfinite(t))
		return;

	if (time_animation_start < 0.0)]=] lottie "${lottie}")
    string(REPLACE [=[	double _unused;
	const double frame_duration = 1.0 / animation->frameRate();
	const double delay = std::modf((t - time_animation_start) / frame_duration, &_unused) * frame_duration;
	if (IsVisible(true))
	{
		if (Context* ctx = GetContext())
			ctx->RequestNextUpdate(delay);
	}]=] [=[	const double duration = animation->duration();
	const double frame_rate = animation->frameRate();
	if (!IsVisible(true) || !std::isfinite(duration) || duration <= 0.0 ||
		!std::isfinite(frame_rate) || frame_rate <= 0.0)
		return;

	if (Context* ctx = GetContext())
	{
		const double pos = GetLottieLoopPosition(t - time_animation_start, duration);
		const double frame = double(animation->frameAtPos(pos));
		const double frame_span = double(animation->frameAtPos(1.0));
		if (frame_span <= 0.0)
			return;
		// rlottie rounds the loop position to the nearest frame. The final frame ends at the loop boundary.
		const double next_pos = Math::Min(1.0, (frame + 0.5) / frame_span);
		const double delay = Math::Max(0.0, (next_pos - pos) * duration);
		// Round forward so an on-demand host wakes at a representable time on the new frame.
		const double deadline = std::nextafter(t + delay, std::numeric_limits<double>::infinity());
		if (std::isfinite(deadline))
			ctx->RequestNextUpdate(deadline - t);
	}]=] lottie "${lottie}")
    string(REPLACE [=[	double _unused;
	// Find the normalized animation progress [0, 1].
	const double pos = std::modf((t - time_animation_start) / animation->duration(), &_unused);]=]
        [=[	const double pos = GetLottieLoopPosition(t - time_animation_start, animation->duration());]=] lottie "${lottie}")
    sharp_write_guarded_rmlui_source("${output}" "${lottie}"
        "9ddf12a118fc002f09eeba1e24696b85068d91a688c9b1bdd4cc6fbbb1ce1b04")
endfunction()
