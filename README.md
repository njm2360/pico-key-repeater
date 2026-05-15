# Pico Key Repeater

Raspberry Pi PicoをUSB HID複合デバイスとして動作させるキーボード連打ツールです
基本的には付属の管理ツールで設定、およびオンオフの切替をします。以下は参考情報です。

## HIDコマンド仕様

### フレーム形式

HID Genericインタフェース(IF1)は64バイト固定のIN/OUTレポートを使う。Report IDなし。

ホスト → デバイス(OUT)も、デバイス → ホスト(IN)も同一構造:

| オフセット | サイズ | フィールド | 意味                                         |
| ---------- | ------ | ---------- | -------------------------------------------- |
| 0          | 1      | `cmd`      | コマンドID                                   |
| 1          | 1      | `seq`      | 任意の通番。レスポンスでそのままエコーされる |
| 2          | 1      | `status`   | OUTでは0固定。INでは結果コード             |
| 3          | 1      | `len`      | `payload`の有効バイト数 (0–60)              |
| 4          | 60     | `payload`  | コマンド依存                                 |

すべての多バイト値はリトルエンディアン

> **HIDAPI経由の注意**: `hid_write()`は先頭バイトにReport IDを要求する。本デバイスはReport ID未使用なので、書込み時は`0x00`を1バイト足して65バイト送ること

### ステータスコード

| 値     | 名前              | 意味                                 |
| ------ | ----------------- | ------------------------------------ |
| `0x00` | `OK`              | 成功                                 |
| `0x01` | `ERR_UNKNOWN_CMD` | 未知のコマンド                       |
| `0x02` | `ERR_BAD_PARAM`   | パラメータ不正 / 範囲外 / 整合性違反 |
| `0x03` | `ERR_BUSY`        | Flash書込み失敗等                   |

### コマンド一覧

| cmd    | 名前            | OUT payload                               | IN payload (OK時)                               |
| ------ | --------------- | ----------------------------------------- | ----------------------------------------------- |
| `0x01` | `GET_STATUS`    | なし                                      | [status_payload](#status_payload-16-b)          |
| `0x02` | `GET_DEVINFO`   | なし                                      | [devinfo_payload](#devinfo_payload-60-b)        |
| `0x10` | `SET_KEY`       | `uint8_t keycode`                         | エコーのみ                                      |
| `0x11` | `SET_INTERVAL`  | `uint16_t interval_ms` (10–10000)         | エコーのみ                                      |
| `0x12` | `SET_PRESS`     | `uint16_t press_ms` (1–500, interval未満) | エコーのみ                                      |
| `0x13` | `SET_ENABLED`   | `uint8_t enabled` (0/1)                   | エコーのみ                                      |
| `0x14` | `SET_LABEL`     | `char label[<=31]` (UTF-8, NUL終端可)     | エコーのみ                                      |
| `0x15` | `SET_WATCHDOG`  | `uint16_t watchdog_ms` (0–60000, 0=無効)  | エコーのみ                                      |
| `0x20` | `SAVE_CONFIG`   | なし                                      | エコーのみ (Flash書込み完了後に応答)            |
| `0x21` | `LOAD_DEFAULTS` | なし                                      | 適用後の [status_payload](#status_payload-16-b) |
| `0x30` | `IDENTIFY`      | `uint8_t blink_seconds` (1–10)            | エコーのみ                                      |
| `0x31` | `RESET`         | なし                                      | エコー後 ~100ms で watchdog 再起動              |
| `0x40` | `HEARTBEAT`     | なし                                      | [heartbeat_payload](#heartbeat_payload-2-b)     |

### `status_payload` (16 B)

```c
struct {
    uint8_t  enabled;             // 0/1
    uint8_t  keycode;             // HID Keyboard usage (例: 0x04='a', 0x3E=F5)
    uint16_t interval_ms;
    uint16_t press_ms;
    uint8_t  fw_major;            // 1
    uint8_t  fw_minor;            // 0
    uint8_t  config_dirty;        // SAVE_CONFIG未反映なら1
    uint16_t watchdog_ms;         // 設定中のタイムアウト (0=無効)
    uint16_t watchdog_remain_ms;  // タイムアウトまでの残り ms (停止中/無効時は 0)
    uint8_t  reserved[3];
};
```

### `heartbeat_payload` (2 B)

```c
struct {
    uint16_t remain_ms;  // このハートビート受信直後の残り時間 = watchdog_ms と同値
};
```

### `devinfo_payload` (60 B)

```c
struct {
    uint8_t unique_id[8];   // pico_get_unique_board_id()
    char    serial_hex[17]; // 16桁HEX + NUL
    char    label[32];      // SET_LABELで設定 (NUL終端、空文字可)
    uint8_t fw_major;
    uint8_t fw_minor;
    uint8_t reserved[1];
};
```
