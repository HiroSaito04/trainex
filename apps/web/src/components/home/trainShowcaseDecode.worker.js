import { unpackTrainGLB } from "./trainShowcaseUnpack.js";
self.onmessage = ({data}) => {
  try {
    const bytes = unpackTrainGLB(data);
    self.postMessage({bytes}, [bytes]);
  } catch (error) {
    self.postMessage({error: String(error?.message || error)});
  }
};
