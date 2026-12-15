#include <string.h>
#include <unity.h>

#include "core.h"

using namespace core;

void setUp() {}
void tearDown() {}

static void ringBuffer_WhenFull_DropsOldest() {
  int storage[3];
  core::RingBuffer<int> rb(storage, 3);
  TEST_ASSERT_FALSE(rb.push(1));
  TEST_ASSERT_FALSE(rb.push(2));
  TEST_ASSERT_FALSE(rb.push(3));
  TEST_ASSERT_TRUE(rb.push(4));

  TEST_ASSERT_EQUAL(3, rb.size());
  TEST_ASSERT_EQUAL(1, rb.dropped());
  TEST_ASSERT_EQUAL(2, rb.at(0));
  TEST_ASSERT_EQUAL(4, rb.at(2));
}

static void ringBuffer_PopFront_WrapsAndClampsToSize() {
  int storage[3];
  core::RingBuffer<int> rb(storage, 3);
  for (int i = 1; i <= 5; i++) rb.push(i);  // holds 3,4,5 with head wrapped

  rb.popFront(2);
  TEST_ASSERT_EQUAL(1, rb.size());
  TEST_ASSERT_EQUAL(5, rb.at(0));

  rb.popFront(10);
  TEST_ASSERT_TRUE(rb.empty());
  rb.push(6);
  TEST_ASSERT_EQUAL(6, rb.at(0));
}

static void average_OfSamples_IsMean() {
  uint32_t s[] = {1000, 1002, 1004, 1006};
  TEST_ASSERT_EQUAL_FLOAT(1003.0f, average(s, 4));
  TEST_ASSERT_EQUAL_FLOAT(0.0f, average(s, 0));
}

static void soilPercent_MapsBetweenCalibrationPoints() {
  SoilCalibration cal{2800, 1200};
  float pct;
  TEST_ASSERT_TRUE(soilPercent(2000, cal, &pct));
  TEST_ASSERT_EQUAL_FLOAT(50.0f, pct);

  TEST_ASSERT_TRUE(soilPercent(3100, cal, &pct));  // drier than "in air"
  TEST_ASSERT_EQUAL_FLOAT(0.0f, pct);
  TEST_ASSERT_TRUE(soilPercent(900, cal, &pct));  // wetter than "in water"
  TEST_ASSERT_EQUAL_FLOAT(100.0f, pct);
}

// A probe whose oscillator has stopped sits near 0 V, which the linear map alone would call
// 100 % wet. Measured on 2026-11-28 on a v2.0 probe: 20 mV fed from 3V3, 340 mV from 5 V.
static void soilPercent_FarBelowWetPoint_IsNoReading() {
  SoilCalibration cal{2800, 1200};
  float pct = -1;
  TEST_ASSERT_FALSE(soilPercent(0, cal, &pct));
  TEST_ASSERT_FALSE(soilPercent(20, cal, &pct));
  TEST_ASSERT_FALSE(soilPercent(340, cal, &pct));
  TEST_ASSERT_FALSE(soilPercent(599, cal, &pct));
  TEST_ASSERT_EQUAL_FLOAT(-1.0f, pct);  // untouched, so a stale value can't leak out
  TEST_ASSERT_TRUE(soilPercent(600, cal, &pct));
  TEST_ASSERT_EQUAL_FLOAT(100.0f, pct);
}

static void soilPercent_NoReadingLimit_FollowsCalibration() {
  float pct;
  // A probe that really reads 500 mV in water must not be rejected there.
  TEST_ASSERT_TRUE(soilPercent(500, SoilCalibration{2100, 500}, &pct));
  TEST_ASSERT_EQUAL_FLOAT(100.0f, pct);
  TEST_ASSERT_FALSE(soilPercent(200, SoilCalibration{2100, 500}, &pct));
}

static void soilPercent_WithInvertedCalibration_Fails() {
  float pct;
  TEST_ASSERT_FALSE(soilPercent(2000, SoilCalibration{1200, 2800}, &pct));
  TEST_ASSERT_FALSE(soilPercent(2000, SoilCalibration{1500, 1500}, &pct));
}

static void formatIso8601Utc_FormatsAsUtc() {
  char buf[24];
  TEST_ASSERT_TRUE(formatIso8601Utc(1793359500, buf, sizeof buf));
  TEST_ASSERT_EQUAL_STRING("2026-10-30T11:25:00Z", buf);
  TEST_ASSERT_FALSE(formatIso8601Utc(1793359500, buf, 10));
}

static void buildBatchJson_MatchesIngestContract() {
  Reading storage[4];
  RingBuffer<Reading> rb(storage, 4);
  rb.push({1793359500, 41.5f, 0});                      // soil1
  rb.push({1793359500, 22.25f, static_cast<uint8_t>(channelIndex("air_temp"))});
  rb.push({1793359530, 40.0f, 0});

  char buf[512];
  size_t n = buildBatchJson(rb, 2, buf, sizeof buf);

  TEST_ASSERT_EQUAL_STRING(
      "{\"readings\":["
      "{\"metric\":\"SoilMoisture\",\"value\":41.50,\"recordedAt\":\"2026-10-30T11:25:00Z\",\"channel\":\"soil1\"},"
      "{\"metric\":\"Temperature\",\"value\":22.25,\"recordedAt\":\"2026-10-30T11:25:00Z\",\"channel\":\"air_temp\"}"
      "]}",
      buf);
  TEST_ASSERT_EQUAL(strlen(buf), n);
}

static void buildBatchJson_WhenBufferTooSmall_ReturnsZero() {
  Reading storage[2];
  RingBuffer<Reading> rb(storage, 2);
  rb.push({1793359500, 41.5f, 0});
  char buf[40];
  TEST_ASSERT_EQUAL(0, buildBatchJson(rb, 1, buf, sizeof buf));
}

static void buildBatchJson_FullBatchFitsUploadBuffer() {
  static Reading storage[kMaxBatch];
  RingBuffer<Reading> rb(storage, kMaxBatch);
  for (size_t i = 0; i < kMaxBatch; i++) {
    rb.push({1793359500, 99999.99f, static_cast<uint8_t>(channelIndex("air_humidity"))});
  }
  static char buf[12 * 1024];  // same size as the uploader's buffer
  TEST_ASSERT_GREATER_THAN(0, buildBatchJson(rb, kMaxBatch, buf, sizeof buf));
}

static void classifyUpload_SeparatesPoisonFromTransientFailures() {
  TEST_ASSERT_EQUAL(UploadOutcome::Sent, classifyUpload(204));
  TEST_ASSERT_EQUAL(UploadOutcome::DropBatch, classifyUpload(400));
  TEST_ASSERT_EQUAL(UploadOutcome::Retry, classifyUpload(-1));
  TEST_ASSERT_EQUAL(UploadOutcome::Retry, classifyUpload(401));
  TEST_ASSERT_EQUAL(UploadOutcome::Retry, classifyUpload(404));
  TEST_ASSERT_EQUAL(UploadOutcome::Retry, classifyUpload(429));
  TEST_ASSERT_EQUAL(UploadOutcome::Retry, classifyUpload(503));
}

static void nextBackoffMs_DoublesUpToCap() {
  TEST_ASSERT_EQUAL(kMinBackoffMs, nextBackoffMs(0, 503));
  TEST_ASSERT_EQUAL(2 * kMinBackoffMs, nextBackoffMs(kMinBackoffMs, 503));
  TEST_ASSERT_EQUAL(kMaxBackoffMs, nextBackoffMs(200000, -1));
  TEST_ASSERT_EQUAL(kMaxBackoffMs, nextBackoffMs(0, 401));
}

static void splitArgs_KeepsQuotedSpaces() {
  char line[] = "wifi \"Ev Agi 2.4\"  s3cret";
  char* argv[4];
  size_t argc = splitArgs(line, argv, 4);
  TEST_ASSERT_EQUAL(3, argc);
  TEST_ASSERT_EQUAL_STRING("wifi", argv[0]);
  TEST_ASSERT_EQUAL_STRING("Ev Agi 2.4", argv[1]);
  TEST_ASSERT_EQUAL_STRING("s3cret", argv[2]);
}

static void channelIndex_KnownAndUnknown() {
  TEST_ASSERT_EQUAL(0, channelIndex("soil1"));
  TEST_ASSERT_EQUAL(6, channelIndex("light"));
  TEST_ASSERT_EQUAL(-1, channelIndex("pump1"));
}

// 50 %RH (0x80000) and 25 °C (0x60000) packed the way the sensor sends them.
static void makeAhtFrame(uint8_t* f) {
  const uint8_t body[] = {0x18, 0x80, 0x00, 0x06, 0x00, 0x00};
  memcpy(f, body, sizeof body);
  f[6] = ahtCrc8(f, 6);
}

static void ahtCrc8_MatchesReferenceVector() {
  const uint8_t data[] = {0xBE, 0xEF};  // CRC-8/NRSC-5 (poly 0x31, init 0xFF) reference
  TEST_ASSERT_EQUAL_HEX8(0x92, ahtCrc8(data, 2));
}

static void decodeAht_ConvertsRawValues() {
  uint8_t f[kAhtFrameLen];
  makeAhtFrame(f);
  float t, h;
  TEST_ASSERT_TRUE(decodeAht(f, &t, &h));
  TEST_ASSERT_FLOAT_WITHIN(0.001f, 25.0f, t);
  TEST_ASSERT_FLOAT_WITHIN(0.001f, 50.0f, h);
}

static void decodeAht_RejectsBusyAndCorruptFrames() {
  uint8_t f[kAhtFrameLen];
  float t, h;
  makeAhtFrame(f);
  f[0] |= kAhtStatusBusy;
  f[6] = ahtCrc8(f, 6);
  TEST_ASSERT_FALSE(decodeAht(f, &t, &h));

  makeAhtFrame(f);
  f[2] ^= 0x01;  // one flipped bit on the wire
  TEST_ASSERT_FALSE(decodeAht(f, &t, &h));
}

static void bh1750Lux_ConvertsBigEndianRaw() {
  const uint8_t frame[] = {0x01, 0x2C};  // 300 counts
  TEST_ASSERT_FLOAT_WITHIN(0.001f, 250.0f, bh1750Lux(frame));
  const uint8_t max[] = {0xFF, 0xFF};
  TEST_ASSERT_FLOAT_WITHIN(0.1f, 54612.5f, bh1750Lux(max));
}

int main() {
  UNITY_BEGIN();
  RUN_TEST(ringBuffer_WhenFull_DropsOldest);
  RUN_TEST(ringBuffer_PopFront_WrapsAndClampsToSize);
  RUN_TEST(average_OfSamples_IsMean);
  RUN_TEST(soilPercent_MapsBetweenCalibrationPoints);
  RUN_TEST(soilPercent_FarBelowWetPoint_IsNoReading);
  RUN_TEST(soilPercent_NoReadingLimit_FollowsCalibration);
  RUN_TEST(soilPercent_WithInvertedCalibration_Fails);
  RUN_TEST(formatIso8601Utc_FormatsAsUtc);
  RUN_TEST(buildBatchJson_MatchesIngestContract);
  RUN_TEST(buildBatchJson_WhenBufferTooSmall_ReturnsZero);
  RUN_TEST(buildBatchJson_FullBatchFitsUploadBuffer);
  RUN_TEST(classifyUpload_SeparatesPoisonFromTransientFailures);
  RUN_TEST(nextBackoffMs_DoublesUpToCap);
  RUN_TEST(splitArgs_KeepsQuotedSpaces);
  RUN_TEST(channelIndex_KnownAndUnknown);
  RUN_TEST(ahtCrc8_MatchesReferenceVector);
  RUN_TEST(decodeAht_ConvertsRawValues);
  RUN_TEST(decodeAht_RejectsBusyAndCorruptFrames);
  RUN_TEST(bh1750Lux_ConvertsBigEndianRaw);
  return UNITY_END();
}
