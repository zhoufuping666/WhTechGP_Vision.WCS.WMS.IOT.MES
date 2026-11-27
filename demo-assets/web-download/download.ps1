$ErrorActionPreference = "Continue"
$outDir = "D:\WorkBuddy\WhTechGP\demo-assets\web-download"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$items = @(
  @("gear_3d.jpg","https://live.staticflickr.com/8452/7961186164_4c1ccda42b_b.jpg"),
  @("gear_detail.jpg","https://live.staticflickr.com/1057/1278618271_2457cb2287_b.jpg"),
  @("chip_die.jpg","https://live.staticflickr.com/64/153056995_5ef8b01016_b.jpg"),
  @("ruler_mat.jpg","https://live.staticflickr.com/4154/4980945543_a559a76de9_b.jpg"),
  @("ruler_3cm.jpg","https://live.staticflickr.com/65535/35974643001_25cb12e0b1_b.jpg"),
  @("pcb_side_a.jpg","https://live.staticflickr.com/3276/5854441733_b7e09e84d5_b.jpg"),
  @("pcb_4layer.jpg","https://live.staticflickr.com/8571/15826752433_078974e548_b.jpg"),
  @("pcb_board.jpg","https://live.staticflickr.com/804/39360982490_58dd83a486_b.jpg"),
  @("qr_code_big.jpg","https://live.staticflickr.com/5181/5657264553_659e4afc2c_b.jpg"),
  @("qr_aaron.jpg","https://live.staticflickr.com/6124/6036239039_5cb05fb35c.jpg"),
  @("screws_happy.jpg","https://live.staticflickr.com/3915/14859226204_8c99b89aff_b.jpg"),
  @("screws.jpg","https://live.staticflickr.com/8329/8079455340_c08d286ce4_b.jpg"),
  @("coins_pound.jpg","https://live.staticflickr.com/65535/51851037122_5f9ec63bab_b.jpg"),
  @("scratch_surface.jpg","https://live.staticflickr.com/3399/3341425893_6582bfa9d9_b.jpg"),
  @("scratched_metal.jpg","https://live.staticflickr.com/4077/4747774811_f081dfdc86_b.jpg"),
  @("pipes.jpg","https://live.staticflickr.com/7345/9290143742_d7ae7e8a9e_b.jpg"),
  @("water_pipe.jpg","https://live.staticflickr.com/3114/2763536925_0e14f98243_b.jpg"),
  @("checkerboard.jpg","https://live.staticflickr.com/8476/8098572022_7d129c67ed_b.jpg"),
  @("checkerboard_gray.jpg","https://live.staticflickr.com/2763/4191422980_d785b1b188_b.jpg")
)

foreach ($it in $items) {
  $name = $it[0]; $url = $it[1]
  $path = Join-Path $outDir $name
  try {
    Invoke-WebRequest -Uri $url -OutFile $path -TimeoutSec 30 -UseBasicParsing
    $size = (Get-Item $path).Length
    Write-Output ("OK   {0}  {1} bytes" -f $name, $size)
  } catch {
    Write-Output ("FAIL {0}  {1}" -f $name, $_.Exception.Message)
  }
}
