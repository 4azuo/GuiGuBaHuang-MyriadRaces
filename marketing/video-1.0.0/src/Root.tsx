import { Composition } from "remotion";
import { MyriadRacesVideo } from "./Video";
import { DURATION, FPS } from "./timeline";

export const Root: React.FC = () => (
  // the video of Myriad Races 1.0 (Steam Workshop / Ko-fi / YouTube), on the first 100 s of the song
  <Composition id="MyriadRacesPromo" component={MyriadRacesVideo} durationInFrames={DURATION} fps={FPS} width={1920} height={1080} />
);
